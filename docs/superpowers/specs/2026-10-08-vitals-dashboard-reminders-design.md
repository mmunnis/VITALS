# VITALS sub-project 5: the dashboard and reminders. Design spec

Date: 2026-10-08 · Status: approved in conversation · Sources:
- `docs/VITALS Build Guide.md` ("Dashboard, reminders, and automation")
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1"; §9 "Reminders (5)", §4.6 expiry watches)
- the multi-server spec, `docs/superpowers/specs/2026-10-07-vitals-multi-server-design.md` (leases, startup)
- `docs/design-log.md`
- the approved design, `docs/design-samples/direction-a-nameplate.html` (its Dashboard screen)

## 1. Context

Sub-projects 1–4 and multi-server support are complete (PRs #1–#36). The guide asks:

- **The dashboard answers three questions when a user signs in:**
  - What has not been reviewed or updated in some time? It shows the age, lets the user set the threshold, and lets a system class demand a shorter review cycle.
  - What expires soon? Certificates and secrets, sorted by date, with their system and component and who to contact.
  - What is incomplete? Required fields left empty, or systems with no knowledge entries.
- **Reminder emails:**
  - A reminder for secrets and certificates that expire within a configurable window (90, 30 and 7 days, for example).
  - A reminder when a record passes its review date.
  - Recipients are the system owner and internal support contacts only, never external or vendor contacts, and each reminder links to the record.
- **A reminder log:** someone can acknowledge a reminder and record what was done.
- **How it runs:** a background job with a configurable schedule, sending through SMTP via an internal relay.

**Already in place:**
- `ExpiryWatches` (certificates, secrets, and watched dates).
- Review due dates per class: A every 90 days, B 180, C and D 365.
- `missingRequired` on every record.
- The default reminder windows as settings (90, 30, 7).
- Owner email on records.
- The `supportContacts` core field, with an internal or external flag.
- The design log's promise that the nightly job re-runs the review-date recompute.
- The design log's note that systems without an owner should show as incomplete.
- The design log's note that the SMTP password must be redacted before this sub-project.

## 2. Decisions made with the product owner (2026-10-08)

| Question | Decision |
|---|---|
| How emails are grouped | **One digest per person per run**, grouped by system, each item linking to its record. |
| What acknowledging does | **Quiets the item until its next window** (90 → 30 → 7 → expiry), with a note. Renewing it (changing the date) or marking the record reviewed closes it. |
| Where reminders are set up | **A small Administrator "Reminders" page now:** SMTP relay, sender, schedule, windows, overdue repeat, on/off, and "Send a test email". Configuration can still set these values. |
| Whose items the dashboard shows | **Everything, with a "Mine" switch** (owner or internal contact, matched by the account's email), remembered as a preference. |

## 3. Phases

- **5a:** the dashboard.
- **5b:** reminders.

Each phase is one pull request, done when its plan's own checks pass (no review rounds and no screenshot sign-off; Michael, 2026-10-05). **Samples first:** before building, Direction A samples in `docs/design-samples/sub-project-5/` are approved for anything the approved Dashboard sample lacks. That covers the Mine switch, the review threshold control, incomplete reasons, the Acknowledge dialog, the reminder email, a record's reminders history, the Reminders log page and the Reminders settings page.

### 5a. The dashboard

- **The start page:** the dashboard becomes the start page (`/`, `/dashboard`), and the rail's Dashboard item stops being a placeholder.
- **Four panels:**
  1. **Expiring soon:** certificates, secrets and watched dates (contract renewals, for example) from `ExpiryWatches`.
     - Sorted by date, including items already expired.
     - Each shows days left and severity: critical within 7 days, warning within 30, upcoming within 90.
     - Each names its system › component, kind, and who to contact (the owner and the first internal support contact).
  2. **Needs review:**
     - Records past their review date, or not reviewed within the user's threshold (a preference, `dashboard.reviewThresholdDays`, default off).
     - Each shows the age against the class's cycle.
  3. **Incomplete:** records with required fields empty (which ones), systems with no knowledge entries, and systems without an owner email. Each row says what is missing.
  4. **Recently updated by you:** the signed-in user's latest changes, from the audit log.
- **Archived records are left out.**
- **The "Mine" switch:**
  - It narrows every panel to records where the signed-in user's account email is the owner email, or an internal support contact's email. Matching ignores case.
  - It is remembered as `dashboard.mine`.
  - An account with no email gets the switch disabled, with a note saying why.
- **Panels:** each panel pages, with its size saved (`pageSizes.dashboard.*`), and links to the record.
- **Acknowledge (from 5b):** expiring and overdue rows gain "Acknowledge", and an acknowledged row shows who acknowledged it, when, and the note.
- **API:** `GET dashboard?mine=&reviewThresholdDays=&page...` returns the four panels with counts (Readers).
- **Contact matching:** the Mine filter needs contacts' emails without querying inside JSON, so a `RecordContacts` table (record id, email lower-cased, internal) is refreshed on every save, like the other projections (spec 1 §4.6). A one-off pass fills it for existing records.

### 5b. Reminders

- **The job:**
  - **Where it runs:** a hosted service on every server. It claims each daily run with a database lease (the bulk export pattern), so exactly one server runs it.
  - **When it runs:** daily at the configured time (`Reminders:RunAt`, default 07:00 server-local), and once at the next start if a run was missed. It never runs twice in a day, and it doesn't run when reminders are off.
  - **First step:** it re-runs the review-date recompute for every system (the design log's backstop).
- **The planner** is pure: no side effects, fully tested.
  - **Expiries:** for each watched item it finds the windows crossed (the settings' windows, default 90, 30 and 7, plus "expired"). An item is due at the smallest window it has crossed and not yet been sent or acknowledged at.
  - **Reviews:** each overdue review is due when it first goes overdue, then every `Reminders:OverdueRepeatDays` (default 7) until the record is reviewed.
  - **Recipients:** the record's owner email, plus internal support contacts with an email. Components use their system's owner and contacts too. External contacts are never included, and addresses are checked and de-duplicated, ignoring case.
- **The sender:**
  - It records each item's window as "sent" before emailing (`ReminderItems`, `ReminderDeliveries`), so a crash mid-run never sends a digest twice.
  - It sends one digest per recipient: items grouped by system, each with its kind, name, date, days left or overdue age, a link to the record, and an "Acknowledge" link.
  - Delivery failures are recorded per digest and retried at the next run.
- **Email:**
  - MailKit (MIT, pinned) behind `IEmailSender`, with a test double in tests.
  - Messages are plain text plus HTML in Direction A's look, and carry nothing secret.
  - Links use `Reminders:PublicBaseUrl`, the address people use to reach VITALS, which is required when reminders are on.
- **Acknowledging:**
  - Editors acknowledge an item, from the dashboard or from the record page (opened by the email's link, after sign-in), with a required note.
  - The item is quiet until its next window. Renewing it (its expiry date changes) or marking the record reviewed closes it.
  - The log keeps who, when and the note, and every acknowledgement is audited.
- **Where reminders show:**
  - **Each record:** a reminders history (what was sent, to whom, when; acknowledgements with notes).
  - **Administrators:** a "Reminders" log page with filters (record, recipient, state, date) and delivery failures.
- **The Reminders settings page (Administrators):**
  - **What it sets:** on/off, the SMTP relay (host, port, TLS mode, optional user name and password), the sender name and address, the public base URL, the run time, windows, and overdue repeat days.
  - **"Send a test email":** sends to the signed-in Administrator's email.
  - **Storage:** the settings live in `AppSettings` (`Reminders`). The password is encrypted with the secret-values key, never returned by the API ("Password set" / "Change"), and redacted from the audit log.
  - **Configuration:** configuration (`Reminders:*`) can set the same values, and takes precedence when present, for automated installs. The page then shows those values read-only and says why.
- **Safety:**
  - Reminders are off by default, and the development sample data uses `riverton.example`.
  - The README warns against turning reminders on in a copy of a production database without changing the relay.

## 4. Architecture

- **`Vitals.Data/Dashboard`:** dashboard queries over `ExpiryWatches`, `Records` and `RecordContacts`, plus the audit log for "Recently updated".
- **`Vitals.Data/Reminders`:**
  - the planner (pure);
  - `ReminderService` (sending, acknowledging, history, log);
  - `RemindersSettings` (stored settings, configuration overrides, the encrypted password).
- **`Vitals.Email`** (new, small): `IEmailSender`, the MailKit sender, and the digest renderer (text and HTML).
- **`Vitals.Api`:**
  - the endpoints: `GET dashboard` (Readers); `GET records/{id}/reminders` (Readers); `POST reminders/{id}/acknowledge` (Editors); `GET reminders` (the log, Administrators); `GET` and `PUT settings/reminders` (Administrators); `POST settings/reminders/test` (Administrators);
  - `ReminderJob`, a hosted service using the lease;
  - `EndpointProtectionTests` entries, OpenAPI, and regenerated client types.
- **One migration** adds `RecordContacts`, `ReminderItems`, `ReminderDeliveries` and `ReminderRuns` (the lease and the last run) for both providers.
- **Client:**
  - the dashboard (start page);
  - the Acknowledge dialog;
  - a reminders section on the record page;
  - the Reminders log page;
  - the Reminders settings page, linked from the account menu like Export theme.

## 5. Errors and safety

- **Saves never wait on reminders.** The job's failures are logged and shown on the log page.
- **SMTP failures** are recorded per digest and retried at the next run. "Send a test email" reports the relay's error in plain words.
- **External and vendor contacts are never emailed,** and a test pins it.
- **Links carry no sign-in token:** a forwarded email only opens VITALS's sign-in page.
- **The SMTP password** is encrypted at rest, never returned or logged, and redacted in the audit log.
- **Multiple servers:** the daily run is leased, so only one server sends, and a crashed run is taken over without double-sending.
- **Email content:** text is escaped in the HTML version, and it holds no secret values or attachment contents.

## 6. Testing

- **Planner:**
  - each window, already-expired items, items that skip windows (created at 20 days left), acknowledged items returning at the next window;
  - renewal and review closing items;
  - overdue repeats;
  - archived records, components using their system's people, external contacts excluded, de-duplication.
- **Job:**
  - the lease (one sender across two hosts on one database), missed runs, never twice a day;
  - a crash between recording and sending (no duplicate);
  - SMTP failure and retry;
  - reminders off.
- **Settings:** the password encrypted, never returned and redacted, configuration precedence, and the test email.
- **Dashboard:** each panel's rules, Mine (owner and internal contact, ignoring case, an account with no email), the threshold, paging, archived records left out, and `RecordContacts` refreshed on save.
- **Email:** the digest renders text and HTML, escapes content, and builds links from the public base URL.
- **Api:** roles for every endpoint, acknowledgement auditing, and the log filters.
- **Playwright:**
  - the dashboard as the start page, the Mine switch and the threshold;
  - acknowledging from the dashboard;
  - a record's reminders history;
  - the settings page with a fake SMTP server capturing a test email;
  - accessibility in light and dark.

## 7. Out of scope

- Other notification channels (Teams, Slack, SMS).
- Per-user email preferences or unsubscribe links.
- Reminders to external contacts.
- Calendar invites.
- Reading anything from servers, devices or ServiceNow.

## 8. Open points for the plans

- MailKit's version and licence, checked and pinned.
- Server time zone versus UTC for `Reminders:RunAt`, and how "today" is defined for windows (UTC, as review dates are, per the design log).
- Whether "Recently updated by you" needs an audit index on (user, time).

## Samples approved

Michael approved the samples in `docs/design-samples/sub-project-5/` on 2026-10-08: the dashboard, Acknowledge, the reminder email, and the reminder settings and log.

