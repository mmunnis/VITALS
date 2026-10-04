# VITALS

Vended and In-house Technology Asset Library System: one home for what an IT department knows about every system it runs.

## Requirements

- .NET 10 SDK (10.0.100 or later)
- Node.js 22+ (from Phase 5 of the Foundation, for the Angular client)

## Run

```bash
dotnet run --project src/Vitals.Api
```

The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with an empty database, stop the API and delete the `App_Data` folder.

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
```

To run over plain HTTP instead (no certificate needed), use the `http` launch profile. The API reference opens at http://localhost:5180/scalar:

```bash
dotnet run --project src/Vitals.Api --launch-profile http
```

The API reference (Scalar, at `/scalar`) and the OpenAPI document (`/openapi/v1.json`) are open to everyone in Development. In other environments only administrators see them; `Api:PublishReference` (`Everyone`, `Administrators` or `Nobody`) changes that. Every build also writes the OpenAPI document to `artifacts/openapi/Vitals.Api.json`, without running the API or touching a database.

## Sign in from a script

Every POST, PUT and DELETE needs the antiforgery token, sign-in included. Fetch it first, send it back in the `X-XSRF-TOKEN` header, and use the new token that sign-in and sign-out return. With the default `dotnet run` the API listens on https://localhost:7180, and the development certificate is self-signed, so `curl` needs `-k` (trust the certificate with `dotnet dev-certs https --trust`, shown above, and you can drop it):

```bash
curl -sk -c jar -b jar https://localhost:7180/api/v1/auth/antiforgery
curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(awk '$6=="XSRF-TOKEN"{print $7}' jar)" \
  -d '{"userName":"admin","password":"Vitals-Admin-1"}' https://localhost:7180/api/v1/auth/login
curl -sk -c jar -b jar https://localhost:7180/api/v1/me
```

To sign in through the API reference (Scalar) instead, call `GET /api/v1/auth/antiforgery` first, then copy the value of the `XSRF-TOKEN` cookie (the browser's developer tools show it) into an `X-XSRF-TOKEN` header for `POST /api/v1/auth/login`; the browser keeps the sign-in cookie.

## Create a system from a script

The lookups and templates a system needs are not seeded yet (that arrives with the sample data), so on an empty database an administrator adds them first. After signing in as above (`token` reads the antiforgery token from the cookie jar, and the script uses `jq`; install it if it isn't available: macOS 15 and later include it, and on Windows use `winget install jqlang.jq` or `choco install jq`):

```bash
B=https://localhost:7180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

send -X PUT $B/lookups/SystemType -d '{"expectedVersion":0,"values":[{"code":"Vended","label":"Vended","sortOrder":10,"isActive":true,"reviewCycleDays":null,"inverseLabel":null}]}'
send -X PUT $B/lookups/SystemClass -d '{"expectedVersion":0,"values":[{"code":"A","label":"A","sortOrder":10,"isActive":true,"reviewCycleDays":90,"inverseLabel":null}]}'
TEMPLATE=$(send $B/templates -d '{"name":"Vended System","appliesTo":"system","sections":[],"fields":[]}' | jq -r .id)
send $B/systems -d "{\"name\":\"Harbor HR\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\"}"
```

A save (`PUT systems/{id}`) sends the whole record back with the `concurrencyStamp` it read. If someone else saved in between, the answer is 409 with `currentConcurrencyStamp`, and nothing is saved. The API reference (`/scalar`) lists every endpoint with its request and response.

## Configuration

| Setting | Default | Meaning |
|---|---|---|
| `Database:Provider` | `Sqlite` | `Sqlite` or `SqlServer` |
| `ConnectionStrings:Vitals` | Development: `Data Source=App_Data/vitals.dev.db` | Required outside Development. A relative SQLite path is relative to the API project folder. |
| `Auth:Mode` | `Local` | `Sso` and `Hybrid` arrive with single sign-on; until then they stop startup. |
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
| `Api:PublishReference` | `Administrators` (Development: `Everyone`) | Who can see `/scalar` and `/openapi/v1.json`. |
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.

## Deployment notes

- Never deploy the Development environment. It has an administrator password committed to the repository, cookies that are not HTTPS-only and the developer exception page.
- Outside Development the API must see HTTPS: serve it directly over HTTPS or run it in-process in IIS. Sign-in and every change need it, and the API logs a warning at startup when it is not listening on an HTTPS address. A proxy that terminates TLS does not work yet, because forwarded headers are not supported.
- Keep at least two active administrators. A lockout ends by itself after 15 minutes, but anyone who knows the user name can keep a single administrator locked out with five wrong guesses every 15 minutes. With two administrators, the other one can reset the password and clear the lockout.
- Persist the ASP.NET Core data protection keys (for example in a shared folder or in the database). Without that, every restart, and every second instance, signs everyone out and invalidates antiforgery tokens.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.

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

Neither command needs a database or runs the API. `dotnet test` fails if the model has changes that no migration covers. The API applies pending migrations when it starts.

## Layout

| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.
