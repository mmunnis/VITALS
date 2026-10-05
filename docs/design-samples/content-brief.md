# VITALS design samples: shared brief

Every design direction renders **the same screens with the same content**. The only thing that differs between directions is the visual design. Use this file as the single source for sample content.

## Product in one paragraph

VITALS (Vended and In-house Technology Asset Library System) is where a small IT department documents every system it runs. Technicians record what they know (servers, contacts, certificates, secrets, known problems and fixes) and readers find answers fast, often during an outage. The tone is calm, precise, and practical. It is a tool for people under time pressure, not a marketing site.

Fictional organization: **Riverton County IT** (domain `riverton.gov`, internal `corp.riverton.gov`). The seeded sample data uses `riverton.example` instead, so no sample address belongs to a real domain. Today's date in the samples: **Saturday, October 3, 2026**. Signed-in user: **Marcus Lee** (Editor).

## Required in every sample file

- One stand-alone HTML file. Inline CSS and JS. Inline SVG icons. Google Fonts via `<link>` is allowed, with sensible fallbacks. No other external resources, frameworks, or images.
- All colors, type, spacing, radii, and shadows are defined once as CSS custom properties (design tokens) at the top. Light and dark values. Nothing hard-coded below the token block.
- Theme control with **System / Light / Dark**. System follows `prefers-color-scheme`. The choice persists in `localStorage`.
- App shell with navigation: Dashboard, Systems, Search, Templates, Settings, plus the signed-in user. A global search box (shortcut hint `/` or `Ctrl K`).
- Four screens switched by URL hash: `#dashboard` (default), `#record`, `#edit`, `#search`. Navigation links must move between them.
- A small, discreet tag that says "Design sample · Direction X — Name" and links to `index.html`.
- A "rows per page" control on at least one table or list, to show the user preference (for example "Show 25").
- Responsive down to about 390px wide (the layout may simplify). Visible keyboard focus. Respect `prefers-reduced-motion`.
- Use sentence case, plain verbs, and specific labels. Buttons say what they do ("Save changes", "Add knowledge entry", "Reveal value").

## Screen 1: Dashboard (`#dashboard`)

Answers three questions when someone signs in. Do not use a hero with big vanity numbers. The work queue is the content.

**Expiring soon** (certificates and secrets, sorted by date, showing kind, name, system › component, date, days left, and who to contact)

| Kind | Name | Where | Expires | Contact |
|---|---|---|---|---|
| Certificate | keystone-mgmt.corp.riverton.gov | Keystone Access › Management console | Oct 9, 2026 (6 days) | Ana Okafor |
| Certificate | harbor.riverton.gov (TLS) | Harbor HR | Oct 15, 2026 (12 days) | Dana Whitfield |
| Secret | svc_harbor_sftp | Harbor HR › Payroll export feed | Oct 31, 2026 (28 days) | Dana Whitfield |
| Secret | svc_filestream_ocr | Filestream Imaging › OCR service | Nov 26, 2026 (54 days) | Lena Brooks |
| Certificate | api.311.riverton.gov | 311 Request Hub | Dec 27, 2026 (85 days) | Sam Whitaker |

Severity: up to 7 days is critical, up to 30 days is a warning, up to 90 days is upcoming.

**Needs review** (age since last review compared with the class review cycle: A = 90 days, B = 180, C = 365, D = 365)

| System | Class | Owner | Last reviewed | Status |
|---|---|---|---|---|
| Fleetwise Maintenance | C | Rob Tanaka | Sep 18, 2025 (380 days) | 15 days overdue |
| Permit Portal | A | Jordan Castillo | Mar 5, 2026 (212 days) | 122 days overdue |
| Courtroom Recording | A | Ana Okafor | Jul 10, 2026 (85 days) | Due in 5 days |

**Incomplete**

- Grants Tracker: required field "Support contacts" is empty.
- Fleetwise Maintenance: no knowledge entries.
- GIS Map Services: required field "Production environment" has no servers.

Optional small extras: "Recently updated by you" (Harbor HR, 3 days ago; 311 Request Hub, 9 days ago) and a quick action "New system".

## Screen 2: System record, reading view (`#record`)

**Harbor HR**, the main sample record.

- Type: Vended · Class: A · Template: Vended System (v3)
- ServiceNow CI: `CI0004127` · Harbor HR Production
- Aliases: HRIS, Harbor, the HR system
- Owner: Dana Whitfield · Last reviewed Aug 23, 2026 by Dana Whitfield (41 days ago, next due Nov 21, 2026)
- Short description: Cloud HR and payroll platform used by all 1,900 county employees for time entry, pay, and benefits.
- Long description (rich text, 2 short paragraphs): Northwind hosts the application. Riverton runs the SAML sign-in connector, the nightly roster sync from the ERP, and the payroll export feed to the bank. Most outages that are "ours" involve one of these three components. Vendor-side outages are posted at status.northwind.example.

**Environments**

| Environment | Host | IP | Role | URL |
|---|---|---|---|---|
| Production | hrapp-p01.corp.riverton.gov | 10.20.4.11 | App / SAML connector | https://harbor.riverton.gov |
| Production | hrapp-p02.corp.riverton.gov | 10.20.4.12 | App / roster sync | |
| Production | hrsql-p01.corp.riverton.gov | 10.20.6.30 | Database (export staging) | |
| Integration | hrapp-i01.corp.riverton.gov | 10.30.4.11 | All roles | https://harbor-int.riverton.gov |
| Development | hrapp-d01.corp.riverton.gov | 10.40.4.11 | All roles | |

**Support contacts**

| Name | Role | Phone | Email | Internal or external |
|---|---|---|---|---|
| Dana Whitfield | System owner | x4412 | dana.whitfield@riverton.gov | Internal |
| HRIS Team | Primary support (team) | x4400 | hris@riverton.gov | Internal |
| Priya Raman | Payroll lead (business) | x4471 | priya.raman@riverton.gov | Internal |
| Northwind Support Desk | Vendor support | 1-800-555-0142 | support portal link | External |

**Vendor**: Northwind Cloud Systems · Support portal: support.northwind.example · Contract NW-22-0193 renews Jun 30, 2027 · Escalation: Tier 2 through the portal, then account manager Chris Delgado.

**License and contract** (template section): 2,100 named users · Annual subscription.

**Certificates and secrets**

- Certificate: harbor.riverton.gov (TLS). Issuer Sectigo RSA OV. Thumbprint `9F:3A:…:C1`. Installed on F5 virtual server `vip-harbor-443`. Expires Oct 15, 2026 (12 days). Renewal: request through the PKI form, the F5 team installs.
- Secret: svc_harbor_sftp. Used by the Payroll export feed. Location `kv/apps/harbor/sftp`. Value stored (hidden; "Reveal value", with a note that viewing is logged). Expires Oct 31, 2026 (28 days).
- Secret: Northwind API client secret. Used by the roster sync. Location `kv/apps/harbor/northwind-api`. No value stored. Expires Feb 14, 2027.

**A field added to this record only** (not in the template): "Maintenance window: Sundays 02:00–04:00 Central (vendor-managed)". Show a subtle mark that it was added to this record only.

**Components** (each has its own record)

- Payroll export feed: Interface · Developed · 3 knowledge entries
- Nightly roster sync: Scheduled job · Developed · 1 knowledge entry
- SAML sign-in connector: Integration · Vended · 2 knowledge entries

**Links**: Depends on Riverton ERP; Integrates with Active Directory; Replaced "PeopleTrack" (retired 2022).

**Attachment**: harbor-architecture.png. Render an inline SVG stand-in diagram (browser → F5 → Northwind cloud; ERP → roster sync; export feed → bank SFTP).

**Common problems and solutions** (knowledge entries, newest first)

1. **KB-0031 Payroll export fails with SFTP timeout.** Component: Payroll export feed. Symptoms: the nightly export job logs "Connection timed out (port 22)" and the bank reports a missing file. Cause: a firmware update on fw-edge-02 reset the outbound rule RIV-HR-SFTP. Solution: re-apply rule RIV-HR-SFTP, then run `Test-NetConnection sftp.northwind.example -Port 22` and re-run the export from the job console. Sep 12, 2026 · Marcus Lee.
2. **KB-0027 Users stuck in a "Session expired" loop after sign-in.** Component: SAML sign-in connector. Cause: clock drift on hrapp-p01. Solution: `w32tm /resync` and confirm the offset is under 2 seconds. Aug 2, 2026 · Dana Whitfield.
3. **KB-0024 Timecards missing for new hires.** Component: Nightly roster sync. Cause: the ERP record has a blank cost center, so the sync skips it. Solution: ask Payroll to fill the cost center; the next sync picks it up. Jun 20, 2026.
4. **KB-0019 Benefits page loads blank in Edge.** Cause: stale site data after a vendor release. Solution: clear site data for harbor.riverton.gov. Apr 8, 2026.
5. **KB-0012 Pay stubs show the prior period.** Vendor cache; open a Northwind ticket and reference "cache flush". Jan 15, 2026.
6. **KB-0008 Open enrollment cutover checklist.** Nov 3, 2025.

**Reading-view behaviour to show**

- Empty fields are hidden. Show a quiet line such as "3 empty fields hidden · Show".
- An on-call summary is easy to reach (who to call, the production URL, top problems). It can be a sticky side panel or a pinned block.
- Actions: Edit, Add knowledge entry (opens a quick-add panel with Title, Symptoms, Cause, Solution; only Title and Solution are required), Mark as reviewed, Export.
- The Export action opens a dialog: format (HTML, Markdown, Word, PDF, JSON, On-call summary) and what to include (Components, Knowledge entries, Attachments, Sensitive fields). Choosing sensitive fields shows a warning that the export will contain sensitive data.
- History hint: "Last changed 3 days ago by Marcus Lee · View history".

## Screen 3: System record, edit view (`#edit`)

The same Harbor HR record in edit mode. Show the form styling for typed fields:

- Text, rich text (a toolbar with a few controls), date, checkbox, number, URL (label + link).
- A repeating server table with an inline validation error: IP `10.20.4.311`, message "10.20.4.311 is not a valid IPv4 address."
- A contact field, a certificate field, and a secret field. The secret value is masked, with a "Store value" option and the vault location.
- Required markers, help text under a field, and the section structure from the template.
- Fields from the template versus fields added to this record only (the maintenance window field).
- An "Add field" control opening a type picker: Text, Rich text, Number, Date, Checkbox, URL, IP address, Host name, Contact, Server, Secret, Certificate, Attachment, List or table, Link to system. Each type has a short description.
- A sticky save bar: "Save changes", "Discard", and "Unsaved changes" status.

## Screen 4: Search results (`#search`)

The query is typed as `sftp timout` (a typo). The results say "Showing results for **sftp timeout**". Each result shows its kind, its location (system › component › field or knowledge entry), a snippet with the matched words highlighted, and why it ranked.

1. Knowledge entry: KB-0031 Payroll export fails with SFTP timeout · Harbor HR › Payroll export feed (title match)
2. Field: "Transfer method: SFTP to sftp.northwind.example, 30 s timeout" · Harbor HR › Payroll export feed › Transfer settings
3. Secret: svc_harbor_sftp · Harbor HR › Payroll export feed
4. Knowledge entry: KB-0044 Scanned batches time out on upload · Filestream Imaging › OCR service (partial match)
5. Field: Long description mentioning "SFTP drop for permit attachments" · Permit Portal

Filters: Kind (System, Component, Field, Knowledge entry, Attachment), System type (Vended, Developed), Class (A–D), Template, Owner, Environment. Show the result count and the search time ("5 results · 38 ms").

## Other systems (for lists and search)

| System | Type | Class | Owner |
|---|---|---|---|
| Harbor HR | Vended | A | Dana Whitfield |
| Keystone Access | Vended | A | Ana Okafor |
| Courtroom Recording | Vended | A | Ana Okafor |
| Permit Portal | Developed | A | Jordan Castillo |
| Grants Tracker | Developed | B | Sam Whitaker |
| Filestream Imaging | Vended | B | Lena Brooks |
| 311 Request Hub | Developed | B | Sam Whitaker |
| GIS Map Services | Vended | B | Lena Brooks |
| Fleetwise Maintenance | Vended | C | Rob Tanaka |
