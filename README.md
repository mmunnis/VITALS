# VITALS

Vended and In-house Technology Asset Library System: one home for what an IT department knows about every system it runs.

![A system's page in VITALS: Harbor HR, from the sample data, with its plate (class, owner, review dates), its sections and the on-call panel](docs/images/system-record.png)

## Requirements

- .NET 10 SDK (10.0.100 or later)
- Node.js 24.15 or later (or 22.22.3 or later), with npm, for the Angular client. `dotnet build` and `dotnet test` don't need it; `dotnet run` and `dotnet publish` do.

## Run

```bash
dotnet run --project src/Vitals.Api
```

This one command starts the API on http://localhost:5180 and, through SpaProxy, the Angular dev server on http://localhost:4200. Open http://localhost:5180: it redirects to the dev server once that is up (a "Launching the SPA proxy" page shows until then). Sign in as `admin`. The dev server reloads the app when a client file changes and sends `/api` to the API, so the browser sees one origin and the sign-in cookie works as in production. Ctrl+C stops both. The first run also installs the client's packages (`npm ci` in `client/`), which takes a minute or two, and `dotnet run` installs them again whenever `client/package-lock.json` changes. Visual Studio and Rider don't run that step: run `npm ci` in `client/` once (and after the lockfile changes) before starting the API from an IDE.

The first run creates a SQLite database at `src/Vitals.Api/App_Data/vitals.dev.db` (ignored by git), applies the migrations, adds the reference data and the sample data (below) and creates the account `admin` with the password `Vitals-Admin-1` (`Seed:AdminPassword` in `appsettings.Development.json`). To start again with a fresh database, stop the API and delete the `App_Data` folder.

The first run also creates the key that secret values are encrypted with, and stores it in your user-secrets for this project (`dotnet user-secrets list --project src/Vitals.Api` shows it). The log says so once: `Created the development secret key 'dev-…' in user-secrets`. Secret values in the development database can only be read with that key, so keep it while you keep the database. `dotnet user-secrets list` prints the key in plain text, so don't paste its output anywhere.

The API reference (Scalar) is at http://localhost:5180/scalar. Development runs over plain HTTP and never redirects to HTTPS (every other environment does). The `https` launch profile also listens on https://localhost:7180; the first time you use HTTPS on a machine, trust the development certificate:

```bash
dotnet dev-certs https --trust
dotnet run --project src/Vitals.Api --launch-profile https
```

The API reference (Scalar, at `/scalar`) and the OpenAPI document (`/openapi/v1.json`) are open to everyone in Development. In other environments only administrators see them; `Api:PublishReference` (`Everyone`, `Administrators` or `Nobody`) changes that. Every build also writes the OpenAPI document to `artifacts/openapi/Vitals.Api.json`, without running the API or touching a database.

## Reference data and sample data

Every database gets the reference data when the API starts, in every environment: the system types (Vended, Developed, Infrastructure), the system classes A to D with their review cycles (90, 180, 365 and 365 days), the environments (Development, Integration, Production), the link types (depends on, integrates with, replaced by), the default settings, and seven templates: Vended System, Developed System, Interface, Integration, Scheduled Job, and, for shared database servers, Database server (a system) and Database (one of its components). The setting `Seed:ReferenceDataVersion` in the `AppSettings` table records which version of the reference data the database has, and each version is added only once. Lookup values, settings and templates that an administrator deletes, renames or changes afterwards stay that way; a later release that adds reference data adds only its new items.

In Development (`Seed:SampleData` is `true` in `appsettings.Development.json`, and nowhere else), an empty database also gets the sample systems of the design samples: Harbor HR with its three components, six knowledge entries, certificates and secrets, a field added to it only and an architecture diagram; Permit Portal, whose review is overdue; Keystone Access, whose management console's certificate expires within a week; and Riverton ERP, Active Directory and PeopleTrack (archived), which Harbor HR's links point at; and SQLCLUS01, a two-node virtual SQL Server cluster with a generic host name and DNS aliases, holding the Payroll database that Harbor HR and its Payroll export feed depend on. Dates are counted from the day the sample data is added, so on that day the certificate is about to expire and the review is overdue. The secret svc_harbor_sftp on the Payroll export feed has a stored value, `not-a-real-password (VITALS sample data)`. Sample data is added only when there are no systems at all, so it never mixes with your own. Outside Development it is not added even when `Seed:SampleData` is `true`, unless `Seed:SampleDataOutsideDevelopment` is `true` as well. To see it on a development database you already have, stop the API and delete the `App_Data` folder; if the sample data cannot be added and the API stops, do the same, or set `Seed:SampleData` to `false`.

## Sign in from a script

Every POST, PUT and DELETE needs the antiforgery token, sign-in included. Fetch it first, send it back in the `X-XSRF-TOKEN` header, and use the new token that sign-in and sign-out return. With the default `dotnet run` the API listens on http://localhost:5180:

```bash
curl -s -c jar -b jar http://localhost:5180/api/v1/auth/antiforgery
curl -s -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(awk '$6=="XSRF-TOKEN"{print $7}' jar)" \
  -d '{"userName":"admin","password":"Vitals-Admin-1"}' http://localhost:5180/api/v1/auth/login
curl -s -c jar -b jar http://localhost:5180/api/v1/me
```

To sign in through the API reference (Scalar) instead, call `GET /api/v1/auth/antiforgery` first, then copy the value of the `XSRF-TOKEN` cookie (the browser's developer tools show it) into an `X-XSRF-TOKEN` header for `POST /api/v1/auth/login`; the browser keeps the sign-in cookie.

While sign-in is SSO only, a password signs in only an active Administrator (and every such sign-in is audited); every other password sign-in is refused with the same 403.

## Signing in with Microsoft

VITALS signs people in with Microsoft Entra ID over OpenID Connect (the authorization code flow with PKCE, `openid profile email`). Microsoft only proves who someone is: each person needs a VITALS account first, with the email their Microsoft account has, and their role is the account's.

1. In the Microsoft Entra admin center, register an app (single tenant). Under Authentication add a **Web** redirect URI: the public address followed by `/signin-oidc` (the Sign-in page shows it, with Copy). Under Certificates & secrets add a client secret, and note when it expires: put that date on the VITALS record for Microsoft Entra ID as a secret, so a reminder warns first. To limit sign-in to some groups, add a groups claim (Token configuration › Add groups claim), ideally "Groups assigned to the application".
2. In VITALS, open Admin › Sign-in (`/admin/sign-in`), fill in the Directory (tenant) ID, a name for the tenant, the Application (client) ID and the secret's value, and **Test the connection** (`POST settings/sign-in/test`): it asks Microsoft, from this server, for the tenant's details and whether it knows the app, signing nobody in. Choose **Hybrid** and save (`PUT settings/sign-in`). Every server uses the new settings from its next sign-in, without a restart.
3. Each person's first "Sign in with Microsoft" links their account, matched by email (the `email` claim, else `preferred_username`), to their Entra object ID; later sign-ins match the link, so a changed email doesn't break it. A sign-in is refused, nothing created, when no account has the email, the account is deactivated or linked to another Microsoft account, the person isn't in an allowed group (or is in too many for Microsoft to send them), or the account is from another tenant; the sign-in page says why.
4. **SSO only** can be chosen once an active Administrator has signed in with Microsoft. Administrators then keep a password, behind a small "Sign in with a VITALS password" link, for when Microsoft isn't working.

Configuration can set all of this instead (`Auth:Mode`, `Auth:Entra:*`, see "Configuration"); the page then shows those settings as read-only. Signing out of VITALS doesn't sign anyone out of Microsoft.

## Create a system from a script

After signing in as above, create a system with one of the seeded templates (`token` reads the antiforgery token from the cookie jar, and the script uses `jq`; install it if it isn't available: macOS 15 and later include it, and on Windows use `winget install jqlang.jq` or `choco install jq`):

```bash
B=http://localhost:5180/api/v1
token() { awk '$6=="XSRF-TOKEN"{print $7}' jar; }
send() { curl -s -c jar -b jar -H "Content-Type: application/json" -H "X-XSRF-TOKEN: $(token)" "$@"; }

TEMPLATE=$(curl -s -b jar $B/templates | jq -r '.[] | select(.name=="Vended System") | .id')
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
curl -s -b jar $B/records/$ID/audit | jq '.items[] | {at, userName, action, entityType}'
```

Record reads show `hasStoredValue` on each secret, never the value. Editors and administrators set, clear and reveal values; readers cannot. Every reveal is recorded in the audit log with who, when, the record and the secret.

Every change to records, templates, knowledge entries, reviews, links, attachments (uploads and deletes, never the stored file name), secret values (never the values), lookups, settings, users and their roles (never passwords) is recorded in the audit log, in the same transaction as the change. `GET records/{id}/audit` is a record's own events, for every reader. `GET audit` is the whole log, for administrators, filtered by `entityType`, `entityId`, `recordId`, `userId`, `action`, `from` and `to`, and by the Audit log's `area`, `who` and `q`; `GET /api/v1/audit?action=passwordReset` finds every password reset (who reset it is `userId`, whose password is `entityId`). Changes are kept for good; sign-in activity only for "Keep sign-in activity for" (see "The audit history").

## The audit history

Every system and component has a **History** view beside its page (`/systems/{id}/history`, `/components/{id}/history`, `GET records/{id}/history`), for everyone who can read it: the record's own changes and those of everything under it (its components, archived ones too; knowledge entries; attachments; links from it and to it, removed ones too; reviews; secret values set, cleared and viewed, never the values; exports). The events of one save are one entry, newest first and grouped by day, a page at a time (`take`, and `before` set to the page's `next` for Show more). Filter by kind (`kind=record,components,…`, each with how many saves it has), by person (`userName`, or `who=automatic` for VITALS) and by dates; the address keeps the filters, so a filtered history can be shared. An opened save shows each changed field by its label in the template version in force when it was saved: short values before and after, long and rich text with the words added and removed marked (worked out in the browser), lists and tables as the rows added, changed and removed, and secrets only as set, replaced or cleared. Every old and new value can be copied; there is no undo.

The **Audit log** (`/admin/audit`, `GET audit/saves`, Administrators) is every save in VITALS the same way, with filters for the area (`records`, `templates`, `users`, `lookups`, `settings`, `signIn`, `exports`), the action (one or more), the person (`userName`; `who=automatic` or `who=noAccount`), the dates and a text that matches the name of what changed and the names and emails in sign-in activity. **Download CSV** (`GET audit/export.csv`, the same filters) streams every matching event, one row per changed field, with when (UTC), who, area, action, what, field, old and new; secrets stay redacted, and a cell a spreadsheet could take for a formula starts with an apostrophe. A complete download is itself logged as an Export; one that breaks off is thrown away and isn't.

**Sign-in activity** is logged too: each sign-in (with Microsoft or a password), each Sign out, each wrong password, each lockout and each refused sign-in, with the browser's address (after the forwarded headers) and its user agent. A user name nobody has is kept only as its first two characters and its length, as people sometimes type a password there. Logging never stops a sign-in: a failure is a warning in the server's log. Sign-in activity is removed once it is older than **Keep sign-in activity for** on the Settings page (30 to 3,650 days, 365 unless changed; `GET audit/retention?days=` says what a shorter period would remove): one server does it each night after 02:00 (its own time zone), under a lease, and logs how many it removed. Changes are never removed.

```bash
curl -s -b jar "$B/records/$ID/history?kind=record,links&take=5" | jq '{total, kinds, saves: [.saves[] | {at, userName, events: [.events[] | {action, what}]}]}'
curl -s -b jar "$B/audit/saves?area=signIn&from=2026-10-01T00:00:00Z" | jq '.saves[0]'
curl -s -b jar -o audit.csv "$B/audit/export.csv?area=signIn"
```

## Attachments

Files are attached to a system or component one at a time, as a multipart form with one part named `file`, and refer to it by id from an attachment field, or as `attachment:{id}` in rich text. Continuing the scripts above:

```bash
ATTACHMENT=$(curl -s -c jar -b jar -H "X-XSRF-TOKEN: $(token)" -F "file=@harbor-architecture.png" $B/records/$ID/attachments | jq -r .id)
curl -s -b jar $B/records/$ID/attachments | jq '.[] | {fileName, contentType, sizeBytes}'
curl -s -b jar -o downloaded.png $B/attachments/$ATTACHMENT
curl -s -b jar $B/attachments/limits
```

The extension must be allowed (`Storage:AllowedExtensions`) and the content must match it: a PNG must really be a PNG. SVG and HTML are never allowed, and neither are `docx`, `xlsx`, `pptx` and `vsdx` files that contain a macro project (`vbaProject.bin`). The legacy `doc`, `xls` and `ppt` formats can carry macros too and are not in the default list; if an administrator allows them, only their signature is checked, so allow them only if that is acceptable. The content type always comes from the extension. Downloads are sent with `X-Content-Type-Options: nosniff` and a Content-Security-Policy that runs nothing; PNG, JPEG, GIF and WebP images are shown inline and everything else downloads. An attachment that the record still uses cannot be deleted, and archived records keep their attachments readable but take no changes. Files are kept in the database (in 4 MB chunks), so every server reads the same ones; an attachment whose file couldn't be moved there from the folder it was kept in before (see "Two or more servers") is listed with `available: false` and shows as "File unavailable" until an editor uploads it again. `GET attachments/limits` gives any reader the size limit and the allowed extensions, so the app refuses a file of the wrong type or size before sending it.

## Finding records by name, alias or host name

`GET records/lookup?q=` is the record picker behind "Add link" and "Link to a system": active systems, then components, whose name or one of whose aliases contains `q` (ignoring case), then host names that start with it (a server's host, a server's DNS aliases, and host-name fields such as a database server's generic host name), each saying where it sits. `q` is trimmed and at most 100 characters; under 2 characters finds nothing; `limit` (1 to 50, 20 by default) applies to each of the three.

```bash
curl -s -b jar "$B/records/lookup?q=hrsql" | jq '.[] | {name, match, host: .host.name, source: .host.source}'
```

## Search

`GET search` searches every system, component, field value (a list's items one by one), knowledge entry and attachment, best match first; anyone who can read can search. A query is plain words, "quoted phrases" and `-excluded` words, at most 200 characters (words past the sixteenth are left out and counted in `ignoredWords`); nothing else in it means anything, so `*`, `?`, `~`, `field:` and the like are just characters. Host names, DNS aliases, IP addresses, KB numbers (`KB-0031`, `kb31`), certificate thumbprints and external ids are matched exactly and come first; a host's first label counts as its name when it has a digit (`hrsql-p01` finds `hrsql-p01.corp.riverton.example` exactly; `harbor` of `harbor.riverton.example` stays a word). Otherwise a system's name or alias counts most, then a knowledge entry's title, a component's name, short values and long text. From four letters a word also matches as the start of a word and with a typo (two from eight letters). Filters (each may repeat): `kind` (`system`, `component`, `field`, `knowledgeEntry`, `attachment`), `type`, `class`, `template` (ids), `owner`, `environment`; archived records only with `archived=true`. `sort` is `best` (the default), `newest` or `system` (by the system's name), best match first among equals. Each hit says where it matched (a field, a knowledge entry, a file, its page or sheet and its `sizeBytes`), why it ranked, how many of the query's words and phrases it matched (`termsMatched` of `termsTotal`) and its `date` (a knowledge entry's, an upload's, a record's last change), and has a snippet: HTML with the text escaped and the matches in `<mark>`; its record says its system's type, its owner and its template, a hit on a record's name or an entry's title has `context` (the short description, or the entry's first text), and a hit on a server or host name has `host` (the name that matched, the environment, the addresses, and for a DNS alias the server it points at). The counts give the hits for every value of every filter, and `tookMs` how long the server's index took. `GET search/quick` gives up to three systems and components, knowledge entries, hosts (names and addresses starting with a one-word query) and attachments, for the top bar, with how many hits the query has (`total`, as `GET search` counts them) and how many each group has. Searches have a rate limit of their own (`Api:Limits:SearchRequestsPerWindow`).

```bash
curl -s -b jar "$B/search?q=hhr" | jq '.hits[] | {title, kind, reason, snippet}'
curl -s -b jar "$B/search?q=payroll%20-sftp&class=A&kind=knowledgeEntry&kind=field&pageSize=10" | jq '{total, counts: .counts.class}'
curl -s -b jar "$B/search/quick?q=hrapp" | jq '.hosts[] | {host, record: .hit.record.name}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST $B/search/rebuild
```

In the app, the top bar's search box (press `/` or Ctrl K, ⌘ K on a Mac, from anywhere but a text field) shows quick results after two characters: the arrow keys move through them, Enter opens one, and Enter with none chosen (or "See all results") opens the Search page. On a phone the box opens a full-screen search sheet, a modal dialog that Escape or Cancel closes. The Search page (`/search`, the rail's Search) shows the results with where each matched and why, how long the search took, filters with counts (kind, system type, class, template, owner, environment, archived), the Sort menu (best match, newest, system name) and pages of them, rows per page saved as your preference; the query, filters, sort and page are in its address, so a search can be bookmarked and shared (`/search?q=payroll&kind=knowledgeEntry&class=A&sort=newest`). Snippets are shown as text, never as HTML.

Attachments are searched by their names and the text inside: PDF, Word, Excel, PowerPoint, text, CSV, Markdown and log files are read when they are uploaded, up to 1 MB of text a file and 15 seconds; pictures are not (there is no OCR), nor are archives, Visio drawings or older Office files. A file that can't be read is kept, and found by its name. Files uploaded before search existed are read once in the background when VITALS starts.

Each server keeps its own index (`Search:IndexPath`) and brings it up to date from the database every second, so several servers behind a load balancer converge within seconds; a search answers from the server's own index, and says `rebuilding: true` while that index is being rebuilt (its results may then be incomplete). An administrator's `POST search/rebuild` makes every server rebuild its index from the database. An index written by an older VITALS (4a's, before hosts' first labels, dates and sizes were kept) is rebuilt once when the server starts.

## The dashboard

`GET dashboard` is the work queue people see when they sign in, for anyone who can read, in four panels each paged on its own (`expiringPage`, `expiringPageSize`, `reviewPage`, …, `recentPageSize`; pages of 1 to 100 rows, 5 unless set), with archived records left out and days counted from today's UTC date:

- **Expiring soon:** certificates, secrets and watched dates (such as contract renewals) that expire within 90 days or have expired, soonest first, each with its days left, how soon (critical within 7 days or past, warning within 30, upcoming within 90), its system and component, its owner and its first internal support contact.
- **Needs review:** records past their review date, most overdue first, then, with `reviewThresholdDays` (1 to 3,650; 0 or none is off), records not reviewed (or, never reviewed, added) that many days ago or more, oldest first, each with its age against its class's cycle.
- **Incomplete:** records with required fields left empty (which ones), systems without an owner email, and systems with no knowledge entries on themselves or their components, most gaps first.
- **Recently updated by you:** the records you changed, latest first, with what changed ("Changed Identity and Environments", "Added KB-0031"); exports and reveals aren't changes.

`mine=true` narrows the first three to the records whose owner email or internal support contact's email is your account's email address, ignoring case (a component counts its system's people too). An account without an email gets everything, and the answer's `email` is null: an Administrator sets an account's address on its page (Administration › Users) or with the users API (`email` in `POST users` and `PUT users/{id}`, which must send it, null to clear it).

```bash
curl -s -b jar "$B/dashboard?mine=true&reviewThresholdDays=180&expiringPageSize=10" | jq '{email, mine, systems, expiring: [.expiring.items[] | {name, daysLeft, severity, record: .record.name}]}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X PUT -H 'Content-Type: application/json' \
  -d '{"displayName":"Dana Whitfield","email":"dana.whitfield@riverton.example","roles":["Editor"],"isActive":true}' "$B/users/<id>"
```

In the app the dashboard is the start page (`/`, `/dashboard`, the rail's Dashboard). "Only mine", the review threshold ("Also show records not reviewed in 180+ days") and each panel's rows per page are saved as your preferences. Owners and contacts are matched through `RecordContacts`, and required fields left empty are read from `MissingFields`: both are rebuilt with every save, and filled in once for records saved before them when a server first starts on this version.

## Administration

The rail's Admin item opens the Administration area (`/admin`) for everyone: Administrators get an overview of each admin page, with what it holds and its last change (`GET admin/overview`); anyone else is told what an Administrator can do there and who the Administrators are (`GET administrators`). Every account's menu, on its name in the top bar, has "Change your password" (`POST me/password`: the current password, then the new one; a wrong current password counts towards the lockout, and every other session ends) and Sign out. The admin pages' old addresses under `/settings/…` still work.

- **Users** (`/admin/users`, `GET users`): every account by name, with its role ladder (R E A: each role includes the ones before it), email, status and last sign-in (and how: with Microsoft or a password), filtered by name, user name or email, role, status and whether it has an email, and paged. While Microsoft sign-in is on (or any account is linked), a Microsoft column says whether each account is linked, and a filter finds them (`microsoft=linked` or `notLinked`). An account's page (`/admin/users/{userName}`, `GET users/by-name/{userName}`) says who it is, its email, status and last sign-in, its Microsoft sign-in (the Microsoft account it is linked to and when, its last Microsoft sign-in, and its link history: linking, unlinking and refused Microsoft sign-ins that named it), and its last 20 changes (`GET users/{id}/activity`). Unlink (`DELETE users/{id}/microsoft-link`) lets the account link again at its next Microsoft sign-in, without signing anyone out. An account without an email is offered the address its records give for its name (`GET users/{id}/suggested-email`).
- **Sign-in** (`/admin/sign-in`, `GET` and `PUT settings/sign-in`): the mode (Local, Hybrid or SSO only, each drawn as the sign-in page it makes, with what saving it does), the Microsoft Entra ID tenant and app (the client secret is stored encrypted with `Secrets:Keys`, never shown again, and audited only as changed), the redirect URI to register, the allowed groups, and Test the connection, beside how sign-in stands: the accounts linked, the Administrators linked, the last Microsoft sign-in and the Microsoft sign-ins refused in the last 7 days. See "Signing in with Microsoft".
- **Accounts:** New user (`POST users`) takes a name, a user name (suggested from the name), an optional email and one role; VITALS makes the password (three words and a number, "Tidal-ferry-cobalt-47") and shows it once, as it does for Reset password (`POST users/{id}/reset-password`): neither is kept anywhere it could be read again. No two accounts share an email address, whatever its capitals. Deactivating an account (`PUT users/{id}` with `isActive: false`) signs it out everywhere and keeps its name on everything it did; reactivating it can set a new password too. Nobody can deactivate their own account, remove their own Administrator role or reset their own password, and VITALS always keeps one active Administrator (each a 409 that says why).
- **Lookups** (`/admin/lookups/{list}`): system types, system classes with their review cycles (changing one moves the class's review dates, and the page says which become overdue first), environments, and link types with their inverse labels. A value's code never changes; its label, its place (Move up and Move down, or dragging) and whether it's offered can. A value in use (`GET lookups/{category}/usage`) can't be deleted, only no longer offered. The whole list is saved at once (`PUT lookups/{category}`) with the version read.
- **Templates** (`/admin/templates`, `GET templates/register`): every template, systems' first, with its code, its current version and who published it, its draft if it has one, and how many records use each version (each count opens the template's Records view); archived ones behind a switch. New template (`POST templates/drafts`) asks for a name, unique among active templates, and whether it is for systems or components, and opens a draft that starts with the core fields and a Certificates and secrets section: nobody can choose it until version 1 is published. A template's name and description save at once and aren't versioned (`PUT templates/{id}/details`). Archive (`DELETE templates/{id}`) stops offering it for new records, while the records made with it keep working; Restore (`POST templates/{id}/restore`) offers it again.
- **A template** (`/admin/templates/{id}`) has three views. **Fields** edits its draft (`GET`, `PUT` and `DELETE templates/{id}/draft`, for Administrators only; at most one per template): sections added, renamed, moved and removed when empty; fields added with the type tiles, moved within and between sections, and given a label, a key (from the label until a version with the field is published, then fixed, with its type and a list's item type), help, Required, Pinned and their type's own settings, such as which link types a "Link to a system" allows (`linkTypes`: the edit page offers only those). The core fields can be relabelled, not removed, retyped or moved out of their section. A field the draft removes stays in place, hatched, with Put back, until publishing. The draft saves itself a moment after each change with the `concurrencyStamp` it read, so two Administrators can't overwrite each other's draft (a 409); a draft saves even with problems, which show on their fields, and only publishing is refused. **Preview** draws the edit page of a new record made with the draft. **Records** lists the records made with the template, oldest version first, those on older versions unless All is chosen (`GET templates/{id}/records?olderThan=`), each linking to its "Review template update".
- **Review and publish** (`/admin/templates/{id}/publish`, `GET templates/{id}/draft/review`) says what the draft adds, removes and changes compared with the version it started from, and what each change does to the records that use the template: none loses a value (a removed field's values stay on each record as a field of its own), a record with a field of its own under an added field's key takes it over, and values that break a new rule are kept and asked for on the edit page. Publish (`POST templates/{id}/draft/publish`) makes it the next version: new records start from it, and every existing record keeps its version and offers the update until its editor accepts. If someone published another version since the draft was started, Publish is refused (409) and the page shows what they changed; "Bring version N into my draft" (`POST templates/{id}/draft/bring-in`) merges their changes in, the draft's own winning where both changed the same thing, and the draft then publishes as the version after theirs.
- **Settings** (`/admin/settings`, `GET` and `PUT settings`): the organization's name, shown on the sign-in page, above the dashboard and on every record's plate, and used by exports whose theme has none (anyone can read it, even before signing in: `GET organization`); the default review cycle (1 to 3,650 days) for records whose class has none; the public address, the start of every link in a reminder email (a bare origin such as `https://vitals.example.org`, needed while reminders are on); and how long sign-in activity is kept (`signInRetentionDays`, 30 to 3,650 days; a save that leaves it out keeps it), with what a shorter period would remove.
- **Audit log** (`/admin/audit`): every save in VITALS, filtered, with Download CSV; the overview's row says the newest change, the changes of the last 7 days, today's sign-ins, the failures of the last 7 days and how long sign-in activity is kept. An account's Recent activity (changes only) has "See all in the audit log", and the Sign-in page "Sign-in activity". See "The audit history".

```bash
curl -s -b jar "$B/users?q=dana&status=active&page=1&pageSize=10" | jq '{total, counts, items: [.items[] | {userName, displayName, email, roles, lastSignInAt}]}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST -H 'Content-Type: application/json' \
  -d '{"userName":"gliu","displayName":"Grace Liu","email":"grace.liu@riverton.example","roles":["Reader"]}' "$B/users" | jq '{userName, password}'
curl -s "$B/organization"
```

Every change to accounts, lookups, templates and settings is in the audit log: for templates, creating one, publishing a version, its name and description, archiving, restoring and discarding a draft (saving a draft isn't, until it is published or discarded); for sign-in, the settings (the client secret only as changed), linking an account to Microsoft, unlinking it, and all sign-in activity (see "The audit history").

## Reminders

Once a day VITALS emails the owners and internal support contacts of each system and component about what needs them: certificates, secrets and watched dates as they reach each reminder window (90, 30 and 7 days before, unless set otherwise) and on the day itself, and reviews once they are overdue, then again every 7 days (unless set otherwise) until the record is reviewed. Each person gets one digest a day, in HTML and plain text, with everything of theirs grouped by system; each item links to its record and has an Acknowledge link. External and vendor contacts never get reminders. Reminders are off until an Administrator turns them on.

- **Setting them up:** the Reminder settings page (Administration › Reminder settings, `/admin/reminders`) or `GET` and `PUT settings/reminders`: on or off, the SMTP relay (host, port, None, STARTTLS or TLS, and an optional user name and password; signing in needs STARTTLS or TLS), the sender's name and address, the run time, the windows (1 to 365 days, longest first) and how often an overdue review is reminded again (1 to 90 days). "Send a test email" (`POST settings/reminders/test`) sends a short message to the Administrator's own account address through the relay on the page, saved or not, and says what went wrong in plain words. Settings under `Reminders` in the configuration win over the page and show there as read-only (see "Configuration"). Every link in an email starts with the public address, set on the Settings page (see "Administration"); reminders can't be turned on without it.
- **What an email looks like:** the settings page's "See what a reminder email looks like" (`/admin/reminders/preview`, `GET reminders/preview`, Administrators) shows the digest the run would send the Administrator's own address if it went now, its subject, HTML part and plain-text part side by side, or, when nothing would go to them, a made-up example in the windows and repeat in force, labelled Example. Nothing is sent or recorded. The HTML is shown in a frame sandboxed with no permissions (no scripts, an origin of its own); links start with the public address, or `https://vitals.example.org` until one is set.
- **The password** is encrypted with the secret values' key (`Secrets:Keys`), never returned (the API says only whether one is set), never logged, and recorded in the audit log only as changed. A saved password goes only to the relay it was saved for: changing the host, port, security or user name asks for it again. A password set in the configuration (`Reminders:Smtp:Password`) is used only when the host, port, security and user name are configured too, so the page can't send it to another server.
- **When it runs:** each day at the run time, in the server's time zone, on one server of however many there are (the first to claim the day's run; another takes over a run whose server stopped, without sending twice). A server that was down at the run time runs it when it starts, and a day never has two runs. Everything a run will send is recorded before anything is sent.
- **When a digest isn't delivered:** it is tried again at the next runs, up to three tries in all, and says why each time. When the relay can't be reached, the run's digests wait for the next run. A digest whose items were all acknowledged or closed meanwhile is withdrawn, and one still waiting when the person's next digest is made is merged into it.
- **Acknowledging:** an Editor or Administrator acknowledges an item from the dashboard, the record's page or the email's link, saying what was done (a note of up to 500 characters, required): it is quiet until its next window, or for a repeat (a review). `POST reminders/acknowledge` takes the record, what the reminder is about (`expiry`, with the field and item, or `review`) and its date. A reminder closes when its date is renewed or removed, its record reviewed or archived, or its review date moves to today or later. Every acknowledgement is audited.
- **Reading them:** each record's page has a Reminders section (`GET records/{id}/reminders`, everyone who can read): who the emails go to, and each reminder with its windows, what went to whom, who acknowledged it and why. Administrators read the Reminders log (`/admin/reminders/log`, `GET reminders`): every digest, acknowledgement and closing of the last 7, 30, 90 or 365 days, filtered by record, recipient or person, and state. Digests and runs are kept for a year.
- **Email links** open VITALS as any link does: someone who isn't signed in signs in first and then lands on the record. A link grants nothing by itself.

```bash
curl -s -b jar "$B/settings/reminders" | jq '{enabled, smtp, runAt, timeZone, windows, status}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST -H 'Content-Type: application/json' \
  -d '{"recordId":"<id>","subject":"expiry","fieldKey":"certificates","itemId":"<item>","dueOn":"2026-10-15","note":"Renewal requested."}' "$B/reminders/acknowledge"
curl -s -b jar "$B/reminders?state=notDelivered&days=30" | jq '.entries[] | {at, email, deliveryState, problem}'
```

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.

The on-call panel's "Export on-call summary" makes a record's on-call summary, one printed page for the binder or the wall, as HTML, PDF, Word or Markdown: who to call in order, the production URL and the servers, the three newest knowledge entries with their fixes, the certificates and secrets that have expired or expire within 30 days (names and dates only), and for a database server or a database where to connect and the systems that need it. Its lists are cut to fit the page, and it says how many more are in VITALS. Its look is the approved sample `docs/design-samples/sub-project-3/on-call-summary.html`.

Administrators set the export theme on the Export theme page (`/admin/export-theme`, from Administration): the organization name (the Settings page's when the theme has none) and a logo (PNG or JPEG, up to 1 MB) in every page's header, the accent behind white text (it needs 4.5:1 contrast), the heading and body fonts from the ones VITALS ships, a footer line, and Letter or A4 paper, with a live preview. HTML, PDF and Word exports and on-call summaries are made in it; Markdown and JSON don't change. The theme is stored in the database's settings, and the logo with the attachments.

Anyone can export several systems at once: tick them on the Systems list (or filter it and "Select all N matching these filters", up to 1,000) and choose "Export N systems". Administrators can also export every system with Bulk export (archived systems only when asked for). Either way it is one `.zip` with a file for each system in the chosen format (with its components and knowledge entries), `vitals-export.json` (each system's `vitals.export/v1` envelope, in a list) and `README.txt` (what is inside and which systems; a chosen system deleted meanwhile is named there). Attachments and sensitive fields are always left out. Bulk exports run in the background, one at a time for everyone (whichever server runs them), in the order they were asked for: each person has one waiting or running at a time, sees its place in line, and only they can see or download it. The finished file waits in the database until it is downloaded once or a day has passed; any server sends it. Asking, downloading and each system exported are in the audit log (`BulkExport`, and each system's `Export`).

```bash
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"json","includeSensitive":false}' -o harbor.json $B/records/$ID/export
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"html"}' -OJ $B/records/$ID/export
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf","includeSensitive":true}' -OJ $B/records/$ID/export
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d '{"format":"pdf"}' -OJ $B/records/$ID/export/on-call
curl -s -b jar $B/exports/schema/v1 > vitals.export.v1.schema.json
curl -s -b jar $B/settings/export-theme
JOB=$(curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -H "Content-Type: application/json" -d "{\"format\":\"pdf\",\"systemIds\":[\"$ID\"]}" $B/exports/bulk | jq -r .id)
while [[ "$(curl -s -b jar $B/exports/bulk/$JOB | jq -r .state)" =~ ^(waiting|running)$ ]]; do sleep 2; done
curl -s -b jar -OJ $B/exports/bulk/$JOB/file
```

The HTML file carries its own styles, the app's fonts and the record's images (PNG, JPEG, GIF and WebP, up to 5 MB each and 25 MB in all; SVG never), and a Content-Security-Policy that lets it run no script and load nothing from elsewhere. It reads the same offline, and prints with a running head, page numbers and, when it holds sensitive fields, a notice on every page. Its look is the approved sample `docs/design-samples/sub-project-3/exported-system.html`, in the export theme (by default Direction A on Letter paper); times are in UTC.

The PDF has the same printed look: a header from page 2 (the record and the organization), a footer with the export date, the theme's footer line and "Page x of y" on every page, the sensitive notice in every page's header when it applies, contents with page numbers and bookmarks, and the app's fonts embedded (TrueType files from the fonts' own releases, in `src/Vitals.Export/Fonts/`). It shows PNG and JPEG images. The Word document uses real heading styles (so the navigation pane and a table of contents work; Word asks to update the contents' page numbers when it opens the file), Word tables, numbered and bulleted lists and inline PNG, JPEG and GIF pictures; it names the app's fonts, and Word uses Arial Narrow, Arial and Consolas where they aren't installed.

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, with Admin for the Administration area, and the top bar with the theme switch and the account menu on the user's name: Change your password and Sign out), the Administration area (see "Administration") and the reading screens: the dashboard (the start page; see "The dashboard"), where Editors also acknowledge reminders, the Systems list, each system's and component's page with its on-call panel and its reminders, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

| Command | What it does |
|---|---|
| `npm start` | The dev server on http://localhost:4200, sending `/api` to the API on http://localhost:5180. `dotnet run` starts it for you. |
| `npm test` | The unit tests (Vitest, in Node with jsdom; no browser needed). |
| `npm run lint` | ESLint with the Angular rules. |
| `npm run build` | A production build in `client/dist/vitals/browser`. |
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (the dashboard, with Only mine, the review threshold and paging; an Administrator creating an account that then signs in, resetting its password and deactivating it, renaming and moving a lookup value with the keyboard, and the organization's name on the sign-in page; reminders set up with a mail relay of the test's own that keeps every message and sends nothing anywhere, a test email, the day's run, the log, and acknowledging from the dashboard and from an email's link; reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database (attachments included), bulk exports folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

The client's types for the API are generated from the OpenAPI document that every `dotnet build` writes to `artifacts/openapi/Vitals.Api.json`, and the generated file is committed. After changing an endpoint or a contract, run `dotnet build Vitals.slnx`, then `npm run generate:api` in `client/`, and commit the result. `npm run check:api` (after a build) fails when someone forgot; a CI pipeline should run it.

The edit page shows the whole record as a form, built with Angular's signal forms (`@angular/forms/signals`) over a copy of the record, and saves it whole. Each field type has an editor next to its display in `client/src/app/fields/`, loaded the first time a page needs it; rich text is edited with Tiptap (MIT), which loads only with the edit page's rich-text fields and keeps to the HTML the server keeps. The API decides what is valid: its problems are placed on their fields by path and counted in the outline, and an empty required field never stops a save. New secret values are stored after the record is saved, one by one, and stay on the page if one fails. Files go to the record as soon as they are chosen (two at a time, with their progress, and on while you move to another page): an attachment field holds the ones uploaded through it, and Insert image offers only the record's own images, each with its alt text. Leaving the page, closing the tab or signing out with unsaved changes asks first; nothing is kept in the browser.

The client keeps no tokens of its own. The sign-in cookie is HttpOnly; Angular reads the `XSRF-TOKEN` cookie and sends it back as `X-XSRF-TOKEN` on every POST, PUT and DELETE, and the app fetches a new token at startup and after signing in and out. A 401 from the API sends the user to the sign-in page, which returns them where they were.

## Publish

```bash
dotnet publish src/Vitals.Api -c Release -o out
```

Publishing builds the Angular client for production (`npm ci` if needed, then `npm run build`) and puts it in `out/wwwroot`. `appsettings.Development.json` is left out, so a server never gets the development administrator password or the sample data, whatever environment it is started in. `out/wwwroot/3rdpartylicenses.txt` lists the licences of the client's packages, the fonts' SIL Open Font License among them. The API serves the client's files and answers every other path without a file extension with `index.html`, so a link such as `/systems/…` opens the app there. Paths under `/api`, `/openapi` and `/scalar` never do (nor do variants such as `//api/…`, `/api./…`, `/api;x/…`, or paths with an escaped `%2F` or `%5C`): an unknown API route is still a 404 problem. `index.html` is never cached; the build's own files (`main-…`, `chunk-…`, `styles-…`, `polyfills-…` and the hashed files in `media/`) are cached for a year. Only GET and HEAD get the app.

Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: same-origin`, `Cross-Origin-Opener-Policy: same-origin`, a `Permissions-Policy` that switches off the camera, microphone, geolocation, payment and USB, and a Content-Security-Policy. The app's pages may load scripts, fonts, images and data only from VITALS itself (styles may be inline, because Angular adds component styles that way); `npm run build` fails if `index.html` ever gets an inline script, or a script builds code from text (`eval`, `new Function`), which that policy would block. API responses, the OpenAPI document included, may load nothing. The API reference (Scalar) may also run its own inline scripts and load its fonts from fonts.scalar.com, but still talks only to VITALS. Outside Development only administrators see it.

## Configuration

| Setting | Default | Meaning |
|---|---|---|
| `Database:Provider` | `Sqlite` | `Sqlite` or `SqlServer` |
| `ConnectionStrings:Vitals` | Development: `Data Source=App_Data/vitals.dev.db` | Required outside Development. A relative SQLite path is relative to the API project folder. |
| `Auth:Mode` | (the Sign-in page's; `Local`) | `Local` (passwords), `Hybrid` (Microsoft or a password) or `Sso` (Microsoft; active Administrators keep a password, behind a small link, for when Microsoft isn't working). Given here, it wins over the Sign-in page, which shows it as read-only; any other value stops startup. |
| `Auth:Entra:TenantId`, `Auth:Entra:ClientId`, `Auth:Entra:TenantName` | (the page's; none) | The Microsoft Entra ID tenant and app registration VITALS signs in through (their IDs as Entra shows them), and a name for the tenant (Microsoft's metadata has none). |
| `Auth:Entra:ClientSecret` | (none) | The app's client secret. Set it as an environment variable or in a secret store, with the tenant and client IDs configured too (otherwise it is ignored, and the page says so); set on the page it is stored encrypted with `Secrets:Keys`. |
| `Auth:Entra:AllowedGroups` | (the page's; none) | Entra group object IDs (a list, `Auth__Entra__AllowedGroups__0=…`, or comma-separated): only their members can sign in with Microsoft. None lets anyone with an active account. |
| `Auth:Entra:Instance` | `https://login.microsoftonline.com/` | Where Entra answers, for a national cloud. Configuration only; an `http` address is accepted only on this computer (the end-to-end tests' stand-in). |
| `Seed:AdminPassword` | Development: `Vitals-Admin-1` | Creates the account `admin` (an Administrator) when no users exist. Without it no account is created. A password Identity rejects stops startup. |
| `Seed:ReferenceData` | `true` | Adds the reference data versions the database does not have yet. Only the API tests turn it off. |
| `Seed:SampleData` | `false` (Development: `true`) | Adds the sample systems when the database has no systems. Outside Development it is skipped, with a warning, unless `Seed:SampleDataOutsideDevelopment` is also `true`. Never turn it on in production. |
| `Seed:SampleDataOutsideDevelopment` | `false` | Lets `Seed:SampleData` add the sample systems outside Development (a demonstration server). The sample data stores a known secret value, so this is logged as a warning at startup. |
| `Api:PublishReference` | `Administrators` (Development: `Everyone`) | Who can see `/scalar` and `/openapi/v1.json`. |
| `Api:Limits:MaxRequestBodyBytes` | `4194304` (4 MB) | The largest request body under `/api/v1`. |
| `Api:Limits:UnsafeRequestsPerWindow`, `Api:Limits:WindowSeconds` | `120` per `60` | POST, PUT and DELETE requests allowed per user (or per address when signed out) in each window. |
| `Api:Limits:SearchRequestsPerWindow` | `300` | Searches (`GET search` and `GET search/quick`) allowed per user in each window, counted apart from changes. |
| `Search:IndexPath` | `App_Data/search` | This server's search index (in its `lucene` folder, the only thing VITALS deletes there). A folder of this server's own, on its own disk; startup stops when it holds VITALS itself, is inside the folder VITALS serves its pages from, or can't be written. A relative path is relative to the API project folder. |
| `Search:PollSeconds` | `1` | How often each server reads the database's change feed into its index (0.1 to 60). |
| `Search:BatchSize`, `Search:RebuildBatchSize` | `500`, `25` | Changes applied at a time, and systems read at a time while rebuilding. |
| `Secrets:Keys:{keyId}` | Development: created in user-secrets on the first run | A 32-byte key, base64-encoded, that secret values are encrypted with (AES-256-GCM). Required outside Development: without one the API does not start. A key id is up to 64 letters, digits, dots, dashes and underscores. |
| `Secrets:ActiveKeyId` | Development: created with the key | The key new values are encrypted with. Values written with other configured keys stay readable. |
| `Storage:AttachmentsPath` | `App_Data/attachments` | The folder attachments were kept in before they moved into the database: read once, by the move of its files into the database, and never written or deleted. Startup doesn't need it. A relative path is relative to the API project folder. |
| `DataProtection:CertificateThumbprint` | (none) | A certificate in the CurrentUser or LocalMachine personal store, with its private key, that encrypts the data-protection keys (behind sign-in cookies and antiforgery tokens) in the database. Without it, or `CertificatePath`, the keys are kept unencrypted and the API warns at startup outside Development. |
| `DataProtection:CertificatePath`, `DataProtection:CertificatePassword` | (none) | The same from a PFX file and its password (set the password as an environment variable or in a secret store). Not with `CertificateThumbprint`. |
| `Proxy:KnownProxies`, `Proxy:KnownNetworks` | (none) | The load balancers or proxies in front of VITALS, by IP address (`Proxy__KnownProxies__0=10.0.0.5`) or network (`Proxy__KnownNetworks__0=10.0.0.0/24`): their `X-Forwarded-For` and `X-Forwarded-Proto` are believed, nobody else's. With none listed the headers are ignored. A value that isn't an address or a network stops startup. |
| `Proxy:TrustPrivateNetworks` | `false` | When you don't know or control the load balancers' addresses: `true` believes `X-Forwarded-For` and `X-Forwarded-Proto` from any private or loopback address (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 127.0.0.0/8, fc00::/7, ::1), where in-house load balancers sit. Someone already on the internal network who can reach a server directly could then claim another address or HTTPS; neither grants access. Listing the proxies (above) is stricter. |
| `Proxy:ForwardLimit` | `1` | How many proxies in a row may have added to the forwarded headers (1 to 10), when one sits in front of another. |
| `Startup:LockTimeoutSeconds` | `300` | SQL Server: how long a server waits for another to finish migrating and seeding before it stops (1 to 3,600). |
| `Reminders:Enabled` | (the page's; off) | Turns reminder emails on or off. Any `Reminders` setting given here wins over the Reminder settings page, which shows it as read-only; a value that isn't valid is ignored (the saved one is used), and the page says so. |
| `Reminders:Smtp:Host`, `Reminders:Smtp:Port`, `Reminders:Smtp:Security` | (the page's; port `587`, `StartTls`) | The mail relay: a host name or IP address, a port from 1 to 65535, and `None`, `StartTls` or `Tls`. |
| `Reminders:Smtp:UserName`, `Reminders:Smtp:Password` | (none) | Signing in to the relay, which needs `StartTls` or `Tls`. Set the password as an environment variable or in a secret store, with the host, port, security and user name configured too (otherwise it is ignored, and the page says so); set on the page it is stored encrypted with `Secrets:Keys`. |
| `Reminders:SenderName`, `Reminders:SenderAddress` | `VITALS`, (none) | Who reminder emails come from. Replies go to the address. |
| `PublicAddress` | (the Settings page's; none) | The address people use to reach VITALS, a bare origin (`https://vitals.example.org`): every link in an email starts with it. Needed, with the relay and the sender's address, before reminders can be turned on. Given here, it wins over the Settings page, which shows it as read-only. `Reminders:PublicBaseUrl`, its old key, still works. An address saved with the reminder settings before this version moves to Settings at startup. |
| `Reminders:RunAt` | `07:00` | When the daily run goes, as `HH:mm` in the server's time zone (keep every server in the same one). |
| `Reminders:Windows`, `Reminders:OverdueRepeatDays` | `90,30,7`, `7` | The reminder windows, longest first (a list, or `90,30,7`), and how often an overdue review is reminded again (1 to 90 days). Without `Reminders:Windows` the windows are the ones saved with VITALS's settings (`expiryReminderWindows`), which the page changes. |
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | This server's folder where a bulk export's `.zip` is made before it goes into the database. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself or is inside the folder VITALS serves its pages from, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxBulkExportBytes` | `1073741824` (1 GB) | The largest a bulk export's `.zip` may grow: one that passes it stops and says so ("Export fewer systems at a time"). At most 64 GB. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
| `Storage:AllowedExtensions` | `png`, `jpg`, `jpeg`, `gif`, `webp`, `pdf`, `docx`, `xlsx`, `pptx`, `txt`, `csv`, `vsdx`, `zip` | A list (`Storage__AllowedExtensions__0=pdf` as an environment variable) that replaces the default. VITALS can also check `bmp`, `tif`, `tiff`, `doc`, `xls`, `ppt`, `msg`, `log` and `md`; anything else, and SVG or HTML in any case, stops startup. |

Passwords need at least 12 characters, with a digit, a lower-case letter, an upper-case letter and a symbol (ASP.NET Core Identity's defaults, with a longer minimum). Five failed sign-ins lock an account for 15 minutes; an administrator's password reset unlocks it.

## Deployment notes

- Never deploy the Development environment. It has an administrator password committed to the repository, cookies that are not HTTPS-only and the developer exception page.
- Outside Development the API must see HTTPS: serve it directly over HTTPS, run it in-process in IIS, or put it behind a proxy or load balancer that terminates TLS and either list that proxy in `Proxy:KnownProxies` or `Proxy:KnownNetworks`, or, when you don't know its address, set `Proxy:TrustPrivateNetworks=true`. Sign-in and every change need it, and the API logs a warning at startup when it is not listening on an HTTPS address and no proxy is listed. Never set `ASPNETCORE_FORWARDEDHEADERS_ENABLED`: it believes forwarded headers from anyone.
- Keep at least two active administrators. A lockout ends by itself after 15 minutes, but anyone who knows the user name can keep a single administrator locked out with five wrong guesses every 15 minutes. With two administrators, the other one can reset the password and clear the lockout.
- The data-protection keys behind sign-in cookies and antiforgery tokens are kept in the database (`DataProtectionKeys`), so a restart signs nobody out and every server reads every cookie. Encrypt them with a certificate (`DataProtection:CertificateThumbprint`, or `CertificatePath` and `CertificatePassword`): without one, anyone who can read the database or a backup of it could sign in as anyone, and the API warns at startup. Keep the certificate (and a copy of it) as long as keys it encrypted are in use; a new certificate can't read keys encrypted with the old one, which signs everyone out once. Upgrading to this version signs everyone out once: the keys used to be each server's own, under each server's install folder as the application's name.
- SQLite: if a process is killed in the middle of a migration, a leftover row in the `__EFMigrationsLock` table can stop the next start. Delete that row.
- Set the secret key as environment variables or in a secret store, never in a file in the repository. Make a key with `openssl rand -base64 32`, then set `Secrets__ActiveKeyId=k1` and `Secrets__Keys__k1=<the key>`. Back the key up with the database backups: secret values cannot be read without it.
- Attachments, the export theme's logo and finished bulk exports are kept in the database, so back up the database: it holds all of them (and the data-protection keys). It grows with them: watch its size, as nothing limits how much the editors upload in total, and a bulk export of up to `Storage:MaxBulkExportBytes` (1 GB) waits there for a day. SQLite's file doesn't shrink after files are deleted until it is vacuumed (`VACUUM`, with VITALS stopped).
- Set `Storage:BulkExportsPath` on each server to an absolute folder of its own outside the application folder, with room for a bulk export of every system (one with less than 256 MB free fails at once): the `.zip` is made there, then stored in the database. Bulk exports are kept in the database and run one at a time across all servers; a restart forgets nothing, and a job whose server stops is started again from the beginning by another server once its lease runs out (two minutes), or at once when the server stopped cleanly (a job taken over three times after its server died stops, as one whose files can't be made does). At most 20 wait at once; more are refused until the line moves. A bulk export's file is removed once a download of it has been sent in full; a proxy that buffers responses can make a failed download look sent, so start another if that happens.
- Set `Search:IndexPath` on each server to an absolute folder of its own on that server's local disk (not a network share: Lucene's locking and file handling need a local file system), outside the application folder and outside any folder a web server publishes (the index holds the text of every record and attachment). The API creates it readable by its own account only (where the system has such permissions; on Windows set the folder's permissions), and the index's files follow the account's default permissions (`umask`), so run VITALS under an account of its own. The index is made from the database: there is no need to back it up, and deleting it (with VITALS stopped) makes the server rebuild it. Each server keeps its own index; see "Two or more servers".
- The change feed (`SearchChanges`) keeps a week of changes; a server whose index is further behind than that rebuilds it when it starts.
- Behind IIS, raise the request filtering limit (`maxAllowedContentLength` in `web.config`, 30 MB by default) to at least `Storage:MaxAttachmentBytes` plus 64 KB, or larger uploads are refused before they reach VITALS.
- The framework buffers an upload larger than 64 KB in a temporary file (in `ASPNETCORE_TEMP` if set, otherwise the system temporary folder) until the request ends, and VITALS then stores it, so each upload briefly needs about twice its size in free space. On Linux, point `ASPNETCORE_TEMP` at a folder on a disk, not on a RAM-backed `tmpfs` (`/tmp` often is one), or large uploads use memory. Watch the free space of both folders: there is no total quota.
- To rotate the key, add a new one (`Secrets__Keys__k2`) and make it the active one (`Secrets__ActiveKeyId=k2`). New values use the new key; values stored before stay readable while the old key is configured, and the API warns at startup about stored values whose key is missing. Re-encrypting old values with the new key is not available yet, so keep old keys. Revealing a value whose key is no longer configured (or whose stored bytes were changed) answers 409; the reason is in the API's log. Key ids ignore case: `K1` and `k1` are the same key.

## Two or more servers

VITALS can run on two or more servers behind a load balancer, sharing one SQL Server database (2016 or later). SQLite can't be shared between servers: with SQLite, run one server.

- **Every server the same:** the same connection string, the same secret key (`Secrets__ActiveKeyId`, `Secrets__Keys__…`), the same `Proxy` settings, the same `DataProtection` settings (the same certificate on each), and the same version of VITALS. Keep their clocks in sync (NTP): bulk export leases compare times written by different servers.
- **The load balancer:** point its health probe at `/api/v1/health/ready`. It answers 503 until the server has migrated and seeded the database and built or brought up to date its search index, then 200, and 503 again while the server stops (only for a moment: let the load balancer drain a server before stopping it); `/api/v1/health` only says the process is running. Both answer over plain HTTP too, never redirecting to HTTPS. No sticky sessions are needed: any server reads any sign-in cookie, file and bulk export. List the load balancer in `Proxy:KnownProxies` or `Proxy:KnownNetworks`, or set `Proxy:TrustPrivateNetworks=true` when you don't know its address (see "Deployment notes"), or every signed-out request seems to come from the load balancer's address, and they share one rate limit.
- **Starting:** servers can start together. On SQL Server only one at a time migrates and seeds the database (an application lock, `VITALS:Startup`); the others wait up to `Startup:LockTimeoutSeconds` (300) and then find the work done. A server that waits longer stops, saying so: start it again.
- **What stays on each server:** the search index (`Search:IndexPath`, on the server's own disk; each server builds it from the database and follows the database's changes every second) and the folder where bulk exports are made (`Storage:BulkExportsPath`).
- **Rate limits count per server:** with two servers a person can make up to twice `Api:Limits:UnsafeRequestsPerWindow` changes and `Api:Limits:SearchRequestsPerWindow` searches in a window. To keep the limits, divide them by the number of servers (`Api__Limits__UnsafeRequestsPerWindow=60` and `Api__Limits__SearchRequestsPerWindow=150` for two).
- **Moving existing attachments:** attachments used to be files in `Storage:AttachmentsPath`. After the upgrade, the first server that has that folder (with files in it) copies each one into the database in the background, checks its size and SHA-256 against what was recorded when it was uploaded, and logs when it has finished. Until then a file not moved yet is read from the folder. A file that is missing or has changed is logged, left where it is and shows as "File unavailable" until an editor uploads it again. VITALS never deletes the folder or its files: once the log says the move has finished and the attachments have been checked, keep a copy and remove the folder. Upgrade one server first (the one with the folder), let the move finish, then add the others; a server without the folder leaves the move to one that has it.
- **Upgrading to the dashboard's version:** stop every server on the older version before starting the new one. The first server to start fills in the dashboard's contacts and missing fields for every record (once, under the startup lock); a server still on the older version would save records without them, and those records would show wrongly under Only mine and Incomplete until they are saved again.
- **Reminders:** every server runs the reminder job, and one sends each day's digests: keep every server in the same time zone, as the run time is the server's. Upgrade every server together: a server on an older version neither sends reminders nor closes them when a date is renewed or a record reviewed, so until it is stopped a renewal saved there leaves its reminder open until the next run. After the upgrade reminders are off until an Administrator turns them on.
- **The audit log's clean-up:** every server checks each night whether old sign-in activity is due to be removed, and one does it (a lease in the database); keep every server in the same time zone, as the time is the server's.
- **Microsoft sign-in:** works on any server: a sign-in can start on one and come back to another (the redirect URI is the public address's, and every server reads every sign-in cookie). Each server asks Microsoft itself, so each needs to reach `login.microsoftonline.com` on port 443; Test the connection says whether the server it ran on can. A change on the Sign-in page reaches every server at its next Microsoft sign-in.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.

## Test

```bash
dotnet test Vitals.slnx
cd client && npm ci && npm run lint && npm test && npm run check:api
npm run e2e:install && npm run e2e
```

The .NET tests need no Node.js and never start the Angular dev server. The Markdown and HTML exports and on-call summaries of Harbor HR and SQLCLUS01 are compared with golden files in `tests/Vitals.Export.Tests/Golden/`; when a change to an export is meant, write them again with `VITALS_UPDATE_GOLDEN=1 dotnet test tests/Vitals.Export.Tests --filter Golden` and review the diff. The client's commands need `npm ci` once; the end-to-end tests need .NET and Node.js, and a browser installed once with `npm run e2e:install`.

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
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments, the audit log, search's change feed and documents, the dashboard, and reminders: their settings, planner and daily run, acknowledgements and log). |
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, which limits that code to Microsoft run-time technology such as .NET, which VITALS runs on (accepted on 2026-10-07). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Email` | Sending email through an SMTP relay (MailKit, MIT licence), and the reminder digest and test email in HTML and plain text. |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
| `client/` | The Angular client. |
| `tests/` | xUnit tests. |
| `docs/` | Build guide, design log, specs, plans and design samples. |

Design decisions are recorded in `docs/design-log.md`.

## License

VITALS is under the Zero-Clause BSD licence (0BSD; see `LICENSE`). The packages and fonts it uses keep their own licences.
