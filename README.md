# VITALS

Vended and In-house Technology Asset Library System: one home for what an IT department knows about every system it runs.

## Requirements

- .NET 10 SDK (10.0.100 or later)
- Node.js 22+ (from Phase 5 of the Foundation, for the Angular client)

## Run

```bash
dotnet run --project src/Vitals.Api
```

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
```

To run over plain HTTP instead (no certificate needed), use the `http` launch profile. The API reference opens at http://localhost:5180/scalar:

```bash
dotnet run --project src/Vitals.Api --launch-profile http
```

The API reference (Scalar, at `/scalar`) and the OpenAPI document (`/openapi/v1.json`) are available in the Development environment only.

## Test

```bash
dotnet test Vitals.slnx
```

## Database migrations

SQLite (the default for development and tests) and SQL Server each have their own migrations project. After changing the model in `src/Vitals.Data`, add a migration for both providers. The `dotnet-ef` tool version is pinned in `.config/dotnet-tools.json`:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project src/Vitals.Data.Sqlite --startup-project src/Vitals.Data.Sqlite --output-dir Migrations
dotnet ef migrations add <Name> --project src/Vitals.Data.SqlServer --startup-project src/Vitals.Data.SqlServer --output-dir Migrations
```

Neither command needs a database or runs the API. `dotnet test` fails if the model has changes that no migration covers.

## Layout

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext, entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host and HTTP endpoints. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.
