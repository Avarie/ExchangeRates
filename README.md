# ExchangeRates

Full-stack web application that aggregates, stores, and visualizes Ukrainian Hryvnia (UAH) exchange rates against USD, EUR, GBP, and CNY from both official (NBU) and market/unofficial sources.

**Live Demo:** [chart.pp.ua](https://chart.pp.ua)

![ExchangeRates preview](.github/assets/preview.png)

## Key Features

- **Multi-Source Rate Aggregation:** Collects and compares official central bank rates alongside commercial/market exchange rates in one dashboard.
- **Interactive Historical Charts:** Visualizes currency trends over time across USD, EUR, GBP, and CNY.
- **Scheduled Background Polling:** Automatically fetches and persists new rate snapshots on a regular schedule via background workers.
- **Automated CI/CD Pipeline:** Includes a self-hosted workflow (`.github/workflows`) that builds the .NET & TypeScript assets, applies EF Core migration bundles, and deploys directly to Windows IIS.

## Tech Stack

- **Backend:** ASP.NET Core, Entity Framework Core, Background Services
- **Frontend:** TypeScript, npm asset pipeline
- **Database:** SQL Server / LocalDB
- **Infrastructure & CI/CD:** Windows Server IIS, Cloudflare Tunnel, Automated Workflow Deployment

## Getting Started

### Prerequisites

- .NET SDK (matching `global.json`)
- Node.js
- SQL Server or LocalDB

### Local Setup

1. Configure the database connection string via User Secrets or `appsettings.Development.json`:

   ```bash
   dotnet user-secrets --project ExchangeRates set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=ExchangeRates;Trusted_Connection=True"
   ```

2. Apply EF Core migrations:

   ```bash
   dotnet ef database update --project ExchangeRates
   ```

3. Run the app (npm dependencies are installed and TypeScript is compiled automatically during the build):

   ```bash
   dotnet run --project ExchangeRates
   ```

## Deployment (IIS)

1. Install the ASP.NET Core Hosting Bundle on Windows Server.
2. Configure production settings in `appsettings.Production.json` on the server (preserved across deployments).
3. In IIS Manager, configure the Application Pool with **Start Mode** set to `AlwaysRunning` and **Idle Time-out** set to `0` so scheduled rate collection runs continuously.
