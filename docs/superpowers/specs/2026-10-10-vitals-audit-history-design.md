# VITALS sub-project 7: audit history. Design spec

Date: 2026-10-10 · Status: agreed in conversation · Sources:
- `docs/VITALS Build Guide.md` ("Audit: record who changed what and when … A history view per record is valuable. A full diff is a bonus.")
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1": §4.8 audit, Phase 4a audit endpoints)
- the admin screens spec (an account's recent activity; the Settings page)
- the SSO spec (sign-in modes, Link, Unlink and SignInRefused events)
- the multi-server spec (leases, so only one server runs a daily job)
- `docs/design-log.md` (audit Decisions; "the log is never pruned")

## 1. Context

Every change has been audited since the Foundation (`AuditEvents`).
- **Updates** store only the changed properties, as old and new values.
- **Record documents** store a diff by field key.
- **Secrets** are only ever recorded as redacted.

The API already has `GET records/{id}/audit` (Readers; the record's own events only) and `GET audit` (Administrators; filters by entity, user, action and dates). Neither has a screen. The client shows the log only in an account's last 20 changes, the SSO link history and the dashboard's "Recently updated by you". Nothing shows before and after values.

Sign-in logging is partial. Successful sign-ins only update `LastSignInAt`. Only refused Microsoft sign-ins and break-glass password sign-ins are logged. Nothing is ever removed.

## 2. Decisions made with the product owner (2026-10-10)

| Question | Decision |
|---|---|
| Screens | **Both:** a History tab on system and component pages, and an Admin "Audit log" page. |
| Detail | **Before and after, with words marked:** old and new values for each changed field. Words added or removed are highlighted in text and rich text. Lists and tables show the rows added, removed or changed. |
| A system's history | **The system and everything under it:** its components, knowledge entries, attachments, links, reviews, secrets and exports, with a filter by kind. |
| Sign-ins | **Log all sign-in activity:** successful sign-ins (Microsoft or password), sign-outs, wrong passwords and lockouts. |
| Retention | **Keep changes forever, and prune sign-in events** after a period set on the Settings page (365 days by default). |
| Download | **CSV** of whatever the Audit log's filters show. The download itself is logged. |
| Undo | **No: history is read-only.** Old values can be copied. |
| Who sees a record's history | **Everyone who can read the record:** Readers, Editors and Administrators. |

## 3. Design

### 3.1 The History tab (systems and components)
- **Where it is:** a "History" tab on the record page, for every role that can read the record.
- **What it covers:**
  - **A system:** its own events, plus those of its components, knowledge entries, attachments, links (both those starting from it and those pointing to it), reviews, secret values (set, cleared, revealed) and exports.
  - **A component:** its own events and those of what hangs off it.
  - **Archived components** keep their events in the system's history. Deleted things keep theirs too, because events have no foreign keys.
- **How it's arranged:**
  - **One entry per save:** the events of one save become one entry. It shows who made it, when, a summary (e.g. "Changed Description and Environments"), and the kind and name of what changed.
  - **Order and paging:** newest first, grouped by day, with "Show more" to page back.
- **Filters:** by kind (this record, components, knowledge, attachments, links, reviews, secrets, exports), by person and by date range. They are kept in the address, so a filtered view can be shared.
- **Opening an entry** shows each changed field by its label from the template version in force at the time, falling back to the field key. Each field shows:
  - **Short values** (text, numbers, dates, choices, lookups): old, then new.
  - **Long text and rich text:** one view with the words added or removed highlighted, and a switch to show old and new in full.
  - **Lists and tables:** the rows added, removed or changed, with the changed cells marked.
  - **Links and record references:** the target's name, linked to it.
  - **Secrets:** only "set", "cleared" or "revealed by …", never a value.
  - **Template upgrades:** the version change, then the fields it changed.
  - **Archive, restore, review and export:** described in a sentence.
- **Copying:** each old and new value has a copy button. There is no undo.

### 3.2 The Audit log (`/admin/audit`), for Administrators
- **Coverage:** every audited event, grouped by save like History. It includes records, templates and drafts, knowledge, users and roles, lookups, settings, sign-in settings, exports, reminders acknowledged, and sign-in activity.
- **Filters:**
  - **Area:** Records, Templates, Users and roles, Lookups, Settings, Sign-in, Exports.
  - **Action, person and date range.**
  - **Text search:** matches the name of what changed (a record's name, a template's name, a user name, a lookup label, a setting key) and the email or user name in sign-in events.
  - **Shareable:** filters are kept in the address.
- **Each entry:** the same before-and-after detail as History, with a link to what changed where it still exists.
  - **Sign-in events** show the method (Microsoft or password), the browser's address and its type, and for refusals the reason.
- **Download CSV:** downloads every event matching the current filters, one row per field change. The columns are when, who, area, action, what, field, old and new. Secrets stay redacted. The download is logged as an Export.
- **Links in:**
  - an "Audit log" card on the Administration overview;
  - "See all" on an account's recent activity, which opens the log filtered to that person;
  - "Sign-in activity" on the Sign-in page, which opens it filtered to Sign-in.

### 3.3 Sign-in activity
- **Events:**
  - **A successful sign-in:** with Microsoft or with a password. A break-glass sign-in stays marked as one.
  - **A sign-out.**
  - **A wrong password:** an unknown user name is logged, partly hidden (§3.6 item 7), under `SignIn`.
  - **A lockout.**
  - **Refused Microsoft sign-ins:** already logged; they stay as they are.
- **Recorded with each:** the time, the account when it is known, the method, the client's IP address (after forwarded-headers processing, multi-server spec) and the browser's user agent, cut to a sensible length.
- **Not recorded:** sessions ending by timeout.

### 3.4 Retention
- **Changes** are kept forever.
- **Sign-in events** (sign-in, sign-out, wrong password, lockout and refused sign-ins) are removed once older than "Keep sign-in activity for", a new setting on the Settings page: 30–3,650 days, 365 by default. Changing it is audited.
- **Removal:** one server removes them once a day, under a lease as other jobs do. Each run that removes anything writes one event saying how many it removed and the cut-off date.

### 3.5 API
- **`GET records/{id}/history`** (Readers): the record and everything under it, grouped by save, filtered by kind, person and dates, and paged. Field labels are resolved on the server.
- **`GET audit`:** adds `area` and `q` filters and a grouped form. The existing flat form stays.
- **`GET audit/export.csv`** (Administrators): the same filters. It streams, and is logged.
- **Sign-in events and the retention setting**, with the pruning job.
- **Indexes:** any needed by the new queries, in one migration for SQLite and SQL Server.
- **Docs:** OpenAPI, `EndpointProtectionTests`, and the client types regenerated.
- **Word marking** is computed in the client from the old and new values. The plan chooses a small diff routine or library, within the bundle budget, lazily loaded.

### 3.6 Samples first
Direction A samples in `docs/design-samples/audit-history/`, approved before the plan:
- a system's History tab with entries from the system and its components, the filters, and an open entry showing short values, rich text with words marked, a table, and a secret;
- a component's History;
- an empty and a filtered History;
- the Audit log with filters, sign-in events, a user and role change, a settings change, and the CSV download;
- the overview card and the Settings retention field;
- 390 px widths, and light and dark.

Michael approved the samples in `docs/design-samples/audit-history/` on 2026-10-10, with these choices beyond §3.1–3.5:
1. **History is a second view under the record's plate** (Record | History) at `/systems/{id}/history` (and the component equivalent). The plate and toolbar stay.
2. **Counts:** each kind in the filter shows a count, and the History tab shows a total. This needs new counts from the API.
3. **Words are marked in short text too** (e.g. "annual" → "three-year"), not only in long text.
4. **A new record's History** shows its one "created" entry with "nothing else yet", rather than an empty state.
5. **The browser's name** ("Edge 129 on Windows") is worked out in the client from the stored user agent, which is shown underneath it.
6. **Refused Microsoft sign-ins** also record the IP address and browser from now on.
7. **Unknown user names are partly hidden**, because people sometimes type a password into that box. Only the first two characters and the length are stored and shown (e.g. `js•••• (6 characters)`).
8. **New figures from the API:**
   - the overview row's figures (changes in 7 days, sign-ins today, failures in 7 days, days kept);
   - Settings' estimate of how many events a shorter period would remove.
9. **Retention warning:** before a shorter period is saved, Settings warns that the removed activity can't be brought back, and says that a longer period doesn't restore anything.
10. **CSV:** there is no row limit, because the download streams. A download that breaks off is thrown away rather than saved half-finished, and isn't logged as an Export.
11. **The Audit log pages with "Show more"**, like History, rather than numbered pages.
12. **The Person filter** includes "VITALS (automatic)" and "No account (unknown names)".
13. **An account's recent activity stays changes-only.** Its sign-ins are reached through "See all".
14. **Both logs show names, never "you"**, so a shared link reads the same for everyone.

## 4. Errors and safety
- **Secrets:** they never appear in responses, the CSV or the client, because the log only holds them as redacted.
- **Seeing only what you may see:** a Reader's History contains only the record they can open and what is under it. The Audit log and the CSV are for Administrators only.
- **Sign-in logging must never block or slow sign-in noticeably.** A failure to log is reported in the server log, and sign-in goes on.
- **CSV:** cells starting with `=`, `+`, `-` or `@` are escaped, so spreadsheets don't run them as formulas.

## 5. Testing
- **API:**
  - a system's history including its components, knowledge, attachments, links in both directions, reviews, secrets and exports;
  - grouping by save, filters and paging;
  - labels from the template version in force at the time;
  - the area and text filters;
  - the CSV (its columns, secrets redacted, formula escaping, the download logged);
  - each sign-in event (success by Microsoft and by password, sign-out, wrong password with a known and an unknown user name, lockout);
  - pruning (only sign-in events, under the lease, the summary event);
  - the retention setting;
  - roles.
- **Client:** unit tests for the History tab, the entry detail with each kind of value, word marking, the Audit log page and the setting.
- **Playwright:** an Editor changes a record, and a Reader sees the change with words marked in History. An Administrator filters the Audit log to sign-ins and downloads the CSV. Plus axe in light and dark.
- **Done:** when the plan's own checks pass, with no review rounds and no screenshot sign-off (Michael, 2026-10-05).

## 6. Out of scope
- Undo or restore from history.
- Logging session timeouts.
- Finer roles.
- The Windows and SQL Server first run.
