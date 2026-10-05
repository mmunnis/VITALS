# VITALS

Vended and In-house Technology Asset Library System: one home for what an IT department knows about every system it runs.

## Requirements

- .NET 10 SDK (10.0.100 or later)
- Node.js 22+ (from Phase 5 of the Foundation, for the Angular client)

## Run

```bash
dotnet run --project src/Vitals.Api
```

The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations, adds the reference data and the sample data (below) and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with a fresh database, stop the API and delete the `App_Data` folder.

The first run also creates the key that secret values are encrypted with, and stores it in your user-secrets for this project (`dotnet user-secrets list --project src/Vitals.Api` shows it). The log says so once: `Created the development secret key 'dev-…' in user-secrets`. Secret values in the development database can only be read with that key, so keep it while you keep the database. `dotnet user-secrets list` prints the key in plain text, so don't paste its output anywhere.

The API reference (Scalar) opens at https://localhost:7180/scalar. The first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
```

To run over plain HTTP instead (no certificate needed), use the `http` launch profile. The API reference opens at http://localhost:5180/scalar:

```bash
dotnet run --project src/Vitals.Api --launch-profile http
```

The API reference (Scalar, at `/scalar`) and the OpenAPI document (`/openapi/v1.json`) are open to everyone in Development. In other environments only administrators see them; `Api:PublishReference` (`Everyone`, `Administrators` or `Nobody`) changes that. Every build also writes the OpenAPI document to `artifacts/openapi/Vitals.Api.json`, without running the API or touching a database.

## Reference data and sample data

Every database gets the reference data when the API starts, in every environment: the system types (Vended, Developed), the system classes A to D with their review cycles (90, 180, 365 and 365 days), the environments (Development, Integration, Production), the link types (depends on, integrates with, replaced by), the default settings, and five templates: Vended System, Developed System, Interface, Integration and Scheduled Job. The setting `Seed:ReferenceDataVersion` in the `AppSettings` table records which version of the reference data the database has, and each version is added only once. Lookup values, settings and templates that an administrator deletes, renames or changes afterwards stay that way; a later release that adds reference data adds only its new items.

In Development (`Seed:SampleData` is `true` in `appsettings.Development.json`, and nowhere else), an empty database also gets the sample systems of the design samples: Harbor HR with its three components, six knowledge entries, certificates and secrets, a field added to it only and an architecture diagram; Permit Portal, whose review is overdue; Keystone Access, whose management console's certificate expires within a week; and Riverton ERP, Active Directory and PeopleTrack (archived), which Harbor HR's links point at. Dates are counted from the day the sample data is added, so on that day the certificate is about to expire and the review is overdue. The secret svc_harbor_sftp on the Payroll export feed has a stored value, `not-a-real-password (VITALS sample data)`. Sample data is added only when there are no systems at all, so it never mixes with your own. Outside Development it is not added even when `Seed:SampleData` is `true`, unless `Seed:SampleDataOutsideDevelopment` is `true` as well. To see it on a development database you already have, stop the API and delete the `App_Data` folder; if the sample data cannot be added and the API stops, do the same, or set `Seed:SampleData` to `false`.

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

After signing in as above, create a system with one of the seeded templates (`token` reads the antiforgery token from the cookie jar, and the script uses `jq`; install it if it isn't available: macOS 15 and later include it, and on Windows use `winget install jqlang.jq` or `choco install jq`):

```bash
B=https://localhost:7180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -sk -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

TEMPLATE=$(curl -sk -b jar $B/templates | jq -r '.[] | select(.name=="Vended System") | .id')
send $B/systems -d "{\"name\":\"Fleetwise Maintenance\",\"typeCode\":\"Vended\",\"classCode\":\"C\",\"templateId\":\"$TEMPLATE\"}"
```

A save (`PUT systems/{id}`) sends the whole record back with the `concurrencyStamp` it read. If someone else saved in between, the answer is 409 with `currentConcurrencyStamp`, and nothing is saved. The API reference (`/scalar`) lists every endpoint with its request and response.

## Secrets and the audit log

A secret field (or a list of secrets) holds a description in the record: name, used by, location, owner and expiry. The value itself is stored separately, encrypted, and only for a secret that is already in the saved record. Continuing the script above, with a new system that has a list of secrets of its own, in a field with the key `credentials` (the URL names the field's key, then the secret's id):

```bash
SYSTEM=$(send $B/systems -d "{\"name\":\"Payroll\",\"typeCode\":\"Vended\",\"classCode\":\"A\",\"templateId\":\"$TEMPLATE\",\"values\":{\"credentials\":[{\"name\":\"svc_harbor_sftp\"}]},\"extraFields\":[{\"key\":\"credentials\",\"section\":\"overview\",\"label\":\"Credentials\",\"type\":\"list\",\"settings\":{\"itemType\":\"secret\"}}]}")
ID=$(echo "$SYSTEM" | jq -r .id); SECRET=$(echo "$SYSTEM" | jq -r '.values.credentials[0].id')
send -X PUT $B/records/$ID/secrets/credentials/$SECRET -d '{"value":"an example password"}'
send -X POST $B/records/$ID/secrets/credentials/$SECRET/reveal
curl -sk -b jar $B/records/$ID/audit | jq '.items[] | {at, userName, action, entityType}'
```

Record reads show `hasStoredValue` on each secret, never the value. Editors and administrators set, clear and reveal values; readers cannot. Every reveal is recorded in the audit log with who, when, the record and the secret.

Every change to records, templates, knowledge entries, reviews, links, attachments (uploads and deletes, never the stored file name), secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's history, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`; `GET /api/v1/audit?action=passwordReset` finds every password reset (who reset it is `userId`, whose password is `entityId`). Events are kept for good: there is no retention period yet.

## Attachments

Files are attached to a system or component one at a time, as a multipart form with one part named `file`, and refer to it by id from an attachment field, or as `attachment:{id}` in rich text. Continuing the scripts above:

```bash
ATTACHMENT=$(curl -sk -c jar -b jar -H "X-XSRF-TOKEN: $(token)" -F "file=@harbor-architecture.png" $B/records/$ID/attachments | jq -r .id)
curl -sk -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -sk -b jar -o downloaded.png $B/attachments/$ATTACHMENT
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes.

## Configuration

| Setting | Default | Meaning |
|---|---|---|
| `Database:Provider` | `Sqlite` | `Sqlite` or `SqlServer` |
| `ConnectionStrings:Vitals` | Development: `Data Source=App_Data/vitals.dev.db` | Required outside Development. A relative SQLite path is relative to the API project folder. |
| `Auth:Mode` | `Local` | `Sso` and `Hybrid` arrive with single sign-on; until then they stop startup. |
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
| `Seed:ReferenceData` | `true` | Adds the reference data versions the database does not have yet. Only the API tests turn it off. |
| `Seed:SampleData` | `false` (Development: `true`) | Adds the sample systems when the database has no systems. Outside Development it is skipped, with a warning, unless `Seed:SampleDataOutsideDevelopment` is also `true`. Never turn it on in production. |
| `Seed:SampleDataOutsideDevelopment` | `false` | Lets `Seed:SampleData` add the sample systems outside Development (a demonstration server). The sample data stores a known secret value, so this is logged as a warning at startup. |
| `Api:PublishReference` | `Administrators` (Development: `Everyone`) | Who can see `/scalar` and `/openapi/v1.json`. |
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments are stored in, under generated names. A relative path is relative to the API project folder. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
| `Storage:AllowedExtensions` | `png`, `jpg`, `jpeg`, `gif`, `webp`, `pdf`, `docx`, `xlsx`, `pptx`, `txt`, `csv`, `vsdx`, `zip` | A list (`Storage__AllowedExtensions__0=pdf` as an environment variable) that replaces the default. VITALS can also check `bmp`, `tif`, `tiff`, `doc`, `xls`, `ppt`, `msg`, `log` and `md`; anything else, and SVG or HTML in any case, stops startup. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.

## Deployment notes

- Never deploy the Development environment. It has an administrator password committed to the repository, cookies that are not HTTPS-only and the developer exception page.
- Outside Development the API must see HTTPS: serve it directly over HTTPS or run it in-process in IIS. Sign-in and every change need it, and the API logs a warning at startup when it is not listening on an HTTPS address. A proxy that terminates TLS does not work yet, because forwarded headers are not supported.
- Keep at least two active administrators. A lockout ends by itself after 15 minutes, but anyone who knows the user name can keep a single administrator locked out with five wrong guesses every 15 minutes. With two administrators, the other one can reset the password and clear the lockout.
- Persist the ASP.NET Core data protection keys (for example in a shared folder or in the database). Without that, every restart, and every second instance, signs everyone out and invalidates antiforgery tokens.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Set `Storage:AttachmentsPath` to an absolute folder outside the application folder, so a redeployment that replaces the application folder cannot delete the attachments, and outside any folder a web server publishes. The API creates the folder if needed and does not start when it cannot write there. Back it up with the database: the database holds each file's name and hash, the folder holds its content. Watch its free space: nothing limits how much the editors upload in total.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- The framework buffers an upload larger than 64 KB in a temporary file (in `ASPNETCORE_TEMP` if set, otherwise the system temporary folder) until the request ends, and VITALS then stores it, so each upload briefly needs about twice its size in free space. On Linux, point `ASPNETCORE_TEMP` at a folder on a disk, not on a RAM-backed `tmpfs` (`/tmp` often is one), or large uploads use memory. Watch the free space of both folders: there is no total quota.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.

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
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments and the audit log). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery and the HTTP endpoints. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.
