import type { ArcElement, Chart as ChartJs, ChartData, ChartDataset, Plugin } from "chart.js";
import type { ZoomPluginOptions } from "chartjs-plugin-zoom";

// ---------- types ----------

type Operation = "BUY" | "SELL" | "DIFF";
type Visibility = "block" | "none";

/** Saved in localStorage; the property names are also the request contract of /Data/GetData */
interface Settings {
    Currencies: string[];
    Operations: Operation[];
    Range: string;
    Volatility: Visibility;
}

/** a value per label; null where the source has no data for that date */
type Values = (number | null)[];

/** Models/ChartResult.cs */
interface ChartResult extends ChartData<"line", Values, string> {
    title: string;
    labels: string[];
    datasets: ChartDataset<"line", Values>[];
}

/** /Data/GetVolatility: labels, datasets and percents are JSON strings prepared by PrepareDataTask */
interface VolatilityResponse {
    title: string;
    labels: string;
    datasets: string;
    percents: string;
}

interface VolatilityResult extends ChartResult {
    percents: GaugeItem[];
}

interface GaugeItem {
    id: string;
    title: string;
    value: number;
}

/** Models/FingerPrintData.cs: c - visits counter, i - first visit, d - last visit */
interface Visit {
    c: number;
    i: string | Date;
    d?: string | Date;
}

type LineChart = ChartJs<"line", Values, string>;

// ---------- helpers ----------

const SETTINGS_KEY = "smarap";
const VISITS_KEY = "di_resu";
const OPERATIONS: readonly Operation[] = ["BUY", "SELL", "DIFF"];
const VISIBLE: Visibility = "block";
const HIDDEN: Visibility = "none";

const DEFAULT_SETTINGS: Settings = { Currencies: ["USD"], Operations: ["BUY"], Range: "W", Volatility: HIDDEN };

function byId<T extends HTMLElement = HTMLElement>(id: string): T {
    const element = document.getElementById(id);
    if (!element) throw new Error(`Element #${id} is not found`);
    return element as T;
}

const isOperation = (value: string): value is Operation => (OPERATIONS as readonly string[]).includes(value);
const isChecked = (id: Operation) => byId<HTMLInputElement>(id).checked;
const setChecked = (id: Operation, value: boolean) => { byId<HTMLInputElement>(id).checked = value; };
const cssVar = (name: string) => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
const isNarrow = () => window.matchMedia("(max-width: 640px)").matches;
const whenIdle = (fn: () => void) => "requestIdleCallback" in window ? requestIdleCallback(fn) : setTimeout(fn, 200);

async function postJson<T>(url: string, body: unknown = {}, signal?: AbortSignal): Promise<T> {
    const response = await fetch(url, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(body),
        signal
    });

    if (!response.ok) throw new Error(`${url} returned ${response.status}`);
    return await response.json() as T;
}

// ---------- visitor statistics ----------

// Old fingerprintjs2 ids stay in localStorage and are sent together with the new FingerprintJS id,
// so the server still recognizes returning visitors after the library upgrade.
async function trackVisitor(): Promise<void> {
    if (typeof FingerprintJS === "undefined") return;

    try {
        const agent = await FingerprintJS.load({ monitoring: false });
        const { visitorId } = await agent.get();

        const visits = JSON.parse(localStorage.getItem(VISITS_KEY) ?? "{}") as Record<string, Visit>;
        const now = new Date();

        const visit = visits[visitorId];
        if (visit) visit.c++;
        visits[visitorId] = { ...(visit ?? { c: 0, i: now }), d: now };

        localStorage.setItem(VISITS_KEY, JSON.stringify(visits));

        await postJson("/Data/GerFinDi", visits);
    } catch (e) {
        console.warn("Visitor statistics are not available:", e);
    }
}

// ---------- settings ----------

let chart: LineChart | undefined;

function getControlSet(): Settings {
    const result: Settings = {
        Currencies: [byId<HTMLSelectElement>("selCurrencies").value],
        Operations: OPERATIONS.filter(isChecked),
        Range: byId<HTMLSelectElement>("selRange").value,
        Volatility: byId("volatilityDiv").hidden ? HIDDEN : VISIBLE
    };

    localStorage.setItem(SETTINGS_KEY, JSON.stringify(result));
    return result;
}

function loadSettings(): Settings {
    try {
        const stored = JSON.parse(localStorage.getItem(SETTINGS_KEY) ?? "{}") as Partial<Settings>;
        return { ...DEFAULT_SETTINGS, ...stored };
    } catch {
        return DEFAULT_SETTINGS;
    }
}

function restoreSettings(settings: Settings): void {
    byId<HTMLSelectElement>("selCurrencies").value = settings.Currencies[0] ?? "USD";
    byId<HTMLSelectElement>("selRange").value = settings.Range;
    settings.Operations.filter(isOperation).forEach(x => setChecked(x, true));
    setVolatilityVisible(settings.Volatility === VISIBLE);
}

/** DIFF can't be combined with BUY/SELL, and at least one operation must stay selected */
function validateControlSet(item?: Operation): boolean {
    if (item === "DIFF") {
        setChecked("BUY", false);
        setChecked("SELL", false);
    }

    if (item === "BUY" || item === "SELL") {
        setChecked("DIFF", false);
    }

    if (!OPERATIONS.some(isChecked)) {
        if (item) setChecked(item, true);
        return false;
    }

    return true;
}

// ---------- volatility block ----------

function setVolatilityVisible(visible: boolean): void {
    const btn = byId<HTMLButtonElement>("volatilityBtn");
    byId("volatilityDiv").hidden = !visible;
    btn.textContent = (visible ? btn.dataset["hideTitle"] : btn.dataset["showTitle"]) ?? "";
    btn.setAttribute("aria-expanded", String(visible));
}

function toggleVolatility(): void {
    // hidden is typed boolean | "until-found"; this block only ever uses true/false
    setVolatilityVisible(byId("volatilityDiv").hidden === true);
    getControlSet();
}

// ---------- data ----------

function getChartData(settings: Settings = getControlSet(), signal?: AbortSignal): Promise<ChartResult> {
    return postJson<ChartResult>("/Data/GetData", {
        Currencies: settings.Currencies,
        Operations: settings.Operations,
        Range: settings.Range
    }, signal);
}

async function getVolatilityData(): Promise<VolatilityResult> {
    const data = await postJson<VolatilityResponse>("/Data/GetVolatility");

    // a currency without a single value had too little data in the range to calculate: its gauge would show a false 0
    const datasets = (JSON.parse(data.datasets) as ChartDataset<"line", Values>[])
        .filter(set => set.data.some(value => value !== null));
    const calculated = new Set(datasets.map(set => set.label));

    return {
        title: data.title,
        labels: JSON.parse(data.labels) as string[],
        datasets: datasets,
        percents: (JSON.parse(data.percents) as GaugeItem[]).filter(item => calculated.has(item.id))
    };
}

// ---------- line charts ----------

function applyThemeDefaults(): void {
    Chart.defaults.color = cssVar("--muted");
    Chart.defaults.borderColor = cssVar("--grid");
    Chart.defaults.font.family = cssVar("--font");
}

const updateZoomButton = (target: LineChart) => { byId("zoomResetBtn").hidden = !target.isZoomedOrPanned(); };

function resetZoom(): void {
    if (!chart) return;
    chart.resetZoom();
    updateZoomButton(chart);
}

const zoomOptions: ZoomPluginOptions = {
    limits: { x: { min: "original", max: "original", minRange: 3 } },
    pan: {
        enabled: true,
        mode: "x",
        onPanComplete: ({ chart }) => updateZoomButton(chart as LineChart)
    },
    zoom: {
        mode: "x",
        // plain wheel keeps scrolling the page, Ctrl + wheel zooms
        wheel: { enabled: true, modifierKey: "ctrl" },
        pinch: { enabled: true },
        onZoomComplete: ({ chart }) => updateZoomButton(chart as LineChart)
    }
};

function createLineChart(canvasId: string, data: ChartResult, withZoom: boolean): LineChart {
    const narrow = isNarrow();

    return new Chart<"line", Values, string>(byId<HTMLCanvasElement>(canvasId), {
        type: "line",
        data: data,
        options: {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { mode: "index", intersect: false },
            datasets: {
                line: {
                    // a line continues over dates without data, but that part is drawn dashed;
                    // before its first and after its last value a source has no line at all
                    spanGaps: true,
                    segment: {
                        // segments run between consecutive points; one end is "skipped" (null) inside a bridged gap
                        borderDash: (ctx) => ctx.p0.skip || ctx.p1.skip ? [4, 4] : undefined
                    }
                }
            },
            elements: {
                point: { radius: 0, hoverRadius: 4, hitRadius: 8 },
                line: { borderWidth: 2, tension: 0.25 }
            },
            plugins: {
                title: {
                    display: true,
                    text: data.title,
                    color: cssVar("--text"),
                    font: { size: narrow ? 13 : 15, weight: 600 }
                },
                legend: {
                    position: "bottom",
                    align: "start",
                    labels: {
                        boxWidth: narrow ? 10 : 24,
                        boxHeight: narrow ? 10 : 12,
                        font: { size: narrow ? 11 : 12 },
                        filter: (item) => item.text !== null
                    }
                },
                ...(withZoom ? { zoom: zoomOptions } : {})
            },
            scales: {
                x: {
                    ticks: { maxRotation: 0, autoSkip: true, autoSkipPadding: 16 }
                },
                // the server sends datasets bound to this axis id
                "y-axis-1": {
                    type: "linear",
                    position: "right"
                }
            }
        }
    });
}

/** the request of the latest update; an older, slower response must never overwrite a newer one */
let pendingUpdate: AbortController | undefined;

async function update(item?: Operation): Promise<void> {
    if (!chart || !validateControlSet(item)) return;

    pendingUpdate?.abort();
    const request = pendingUpdate = new AbortController();

    let data: ChartResult;
    try {
        data = await getChartData(getControlSet(), request.signal);
    } catch (e) {
        if (request.signal.aborted) return; // replaced by a newer request
        throw e;
    }

    chart.data = data;
    if (chart.options.plugins?.title) chart.options.plugins.title.text = data.title;
    chart.resetZoom("none");
    chart.update();
    updateZoomButton(chart);
}

// ---------- gauges ----------

const GAUGE_ZONES = [
    { to: 30, color: "#b1b9cb" },
    { to: 70, color: "#8fb9bd" },
    { to: 100, color: "#ff9488" }
] as const;

/** current (animated) needle position of every gauge, 0..100 */
const needleValues = new WeakMap<ChartJs, number>();

/** draws the needle of a half doughnut gauge */
const gaugeNeedlePlugin: Plugin<"doughnut"> = {
    id: "gaugeNeedle",
    afterDatasetsDraw(target) {
        const arc = target.getDatasetMeta(0).data[0] as ArcElement | undefined;
        if (!arc) return;

        const { x, y, outerRadius } = arc.getProps(["x", "y", "outerRadius"], true);
        if (x === null || y === null) return; // not laid out yet

        const value = Math.min(100, Math.max(0, needleValues.get(target) ?? 0));
        const angle = Math.PI + Math.PI * value / 100;
        const length = outerRadius * 0.92;
        const ctx = target.ctx;

        ctx.save();
        ctx.translate(x, y);
        ctx.rotate(angle);

        ctx.beginPath();
        ctx.moveTo(0, -3);
        ctx.lineTo(length, 0);
        ctx.lineTo(0, 3);
        ctx.fillStyle = cssVar("--needle");
        ctx.fill();

        ctx.beginPath();
        ctx.arc(0, 0, Math.max(4, outerRadius * 0.07), 0, Math.PI * 2);
        ctx.fill();
        ctx.restore();
    }
};

function animateGauge(gauge: ChartJs<"doughnut">, valueElement: HTMLElement | null, toValue: number, duration = 900): void {
    const started = performance.now();

    const step = (now: number) => {
        const progress = Math.min(1, (now - started) / duration);
        const eased = 1 - Math.pow(1 - progress, 3);
        const value = toValue * eased;

        needleValues.set(gauge, value);
        gauge.draw();
        if (valueElement) valueElement.textContent = `${Math.round(value)}%`;

        if (progress < 1) requestAnimationFrame(step);
    };

    requestAnimationFrame(step);
}

function createGauge(item: GaugeItem): void {
    const canvas = document.getElementById(`canvas-${item.id}`);
    if (!(canvas instanceof HTMLCanvasElement)) return;

    const box = document.getElementById(`gauge-${item.id}`);
    if (box) box.hidden = false;

    const title = document.getElementById(`gauge-title-${item.id}`);
    if (title && item.title) title.textContent = item.title;

    let from = 0;
    const zones = GAUGE_ZONES.map(z => { const size = z.to - from; from = z.to; return size; });

    const gauge = new Chart<"doughnut">(canvas, {
        type: "doughnut",
        data: {
            datasets: [{
                data: zones,
                backgroundColor: GAUGE_ZONES.map(z => z.color),
                borderWidth: 0
            }]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            rotation: -90,
            circumference: 180,
            cutout: "72%",
            events: [],
            animation: false,
            // room for the needle hub below the arc
            layout: { padding: { top: 2, bottom: 10 } },
            plugins: {
                legend: { display: false },
                tooltip: { enabled: false }
            }
        },
        plugins: [gaugeNeedlePlugin]
    });

    animateGauge(gauge, document.getElementById(`gauge-value-${item.id}`), Number(item.value) || 0);
}

// ---------- start ----------

function bindEvents(): void {
    const refresh = (item?: Operation) => update(item).catch(e => console.error("Unable to update the chart:", e));

    byId("selCurrencies").addEventListener("change", () => refresh());
    byId("selRange").addEventListener("change", () => refresh());

    for (const operation of OPERATIONS) {
        byId(operation).addEventListener("change", () => refresh(operation));
    }

    byId("zoomResetBtn").addEventListener("click", resetZoom);
    byId("volatilityBtn").addEventListener("click", toggleVolatility);
}

async function init(): Promise<void> {
    applyThemeDefaults();

    const settings = loadSettings();
    restoreSettings(settings);
    bindEvents();

    // both requests start now and run in parallel; each part of the page renders as soon as its data arrives
    const chartRequest = getChartData(settings);
    const volatilityRequest = getVolatilityData();
    // if the chart request fails first, init() stops there: don't report this one as an unhandled rejection
    volatilityRequest.catch(() => undefined);

    chart = createLineChart("canvas", await chartRequest, true);
    byId("buttons").hidden = false;

    const volatilityData = await volatilityRequest;
    // nothing could be calculated (missing data in the db): keep the whole volatility block hidden
    if (volatilityData.percents.length === 0) return;

    createLineChart("volatility", volatilityData, false);

    byId("panicMeters").hidden = false;
    volatilityData.percents.forEach(createGauge);
}

init().catch(e => console.error("Unable to load the charts:", e));
whenIdle(() => void trackVisitor());
