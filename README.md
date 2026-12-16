# Hospital Management System (HMS)
Note: Creating MVP projects for learning perpose. 
See [docs/PRD.md](docs/PRD.md) for scope and [docs/BUILD-PLAN.md](docs/BUILD-PLAN.md) for the build order.

## Run it locally
Needs Docker, .NET 10 SDK and Node 22 (Angular 21 does not run on Node 18).

```bash
docker compose up -d                     # SQL Server 2022 on localhost:1433
cd backend && dotnet run --project src/Hms.Api   # http://localhost:5186, migrates and seeds in Development
cd frontend && npm install && npm start  # http://localhost:4200, proxies /api to the API
```

Development login: `admin@hms.local` / `Admin#12345` (from `appsettings.Development.json`; never use in production).

## Test
```bash
cd backend && dotnet test   # starts a throwaway SQL Server container via Testcontainers
```

## Database changes
```bash
cd backend && dotnet ef migrations add <Name> --project src/Hms.Api --output-dir Data/Migrations
```
