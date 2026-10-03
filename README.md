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

## Test

```bash
dotnet test Vitals.slnx
```

## Layout

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Api` | ASP.NET Core host and HTTP endpoints. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.
