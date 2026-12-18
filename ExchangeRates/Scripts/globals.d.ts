// Libraries loaded with classic <script> tags from wwwroot/lib (see _Layout.cshtml and Index.cshtml).
// The npm packages of the same versions are used for their type definitions only.

import type { Chart as ChartJs } from "chart.js";
import type * as FingerprintJs from "@fingerprintjs/fingerprintjs";

// adds zoom/pan options and chart.resetZoom() / chart.isZoomedOrPanned() to the Chart.js types
import type {} from "chartjs-plugin-zoom";

declare global {
    /** chart.umd.min.js: the Chart class with all controllers, elements and scales registered */
    const Chart: typeof ChartJs;

    /** fp.umd.min.js */
    const FingerprintJS: typeof FingerprintJs;
}
