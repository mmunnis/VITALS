# VITALS: the admin screens. Design spec

Date: 2026-10-08 · Status: agreed in conversation (6a); 6b to be designed · Sources:
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1": §4.2 templates, §4.5 lookups and settings, §5 the API, §6 roles)
- the record editor and viewer spec, `docs/superpowers/specs/2026-10-05-vitals-record-editor-viewer-design.md` ("spec 2", §2: the admin screens were set aside as their own sub-project)
- the exports spec (the Export theme page)
- the dashboard and reminders spec (the Reminder settings and log pages; account emails)
- `docs/design-log.md`

## 1. Context

Sub-projects 1–5 and multi-server support are complete (PRs #1–#39). The API already manages:
- users: create, edit roles, reset password, disable, email;
- templates: versioned, with sections and fields;
- lookups;
- settings.

The only admin screens are Export theme, Reminder settings and the Reminders log, reached from the account menu. Everything else needs the API (Scalar). Account emails matter now: "Only mine" and reminders depend on them.

## 2. Decisions made with the product owner (2026-10-08)

| Question | Decision |
|---|---|
| Order | **6a:** an Administration area, Users, Lookups and Settings. **6b:** the template editor, designed separately next. |
| Entry point | **An "Admin" item on the rail**, for Administrators only. It opens an Administration overview. The account menu keeps only personal things. |
| What Administrators can do with accounts | Create; edit name, email and roles; reset the password; deactivate and reactivate; see the person's recent activity. |

## 3. 6a

Done when its plan's own checks pass (no review rounds, no screenshot sign-off; Michael, 2026-10-05). **Samples first:** Direction A samples in `docs/design-samples/admin-6a/` of the overview, Users (list, edit, reset password, recent activity), a Lookups page and Settings, approved before the plan.

### 3.1 The Administration area
- **The rail:** a fifth item, **Admin**, shown only to Administrators. It opens `/admin`, an overview linking to:
  - Users
  - Lookups
  - Settings
  - Templates (a read-only list until 6b)
  - Export theme
  - Reminder settings
  - Reminders log
- **Moved pages:** the existing admin pages move under `/admin/…`. Their old URLs redirect, and the account menu keeps only personal things: the theme and sign-out.
- **Loading:** every admin page loads lazily (the initial bundle is at its budget).

### 3.2 Users (`/admin/users`)
- **The list:** name, user name, email, roles, active or deactivated, and last sign-in. It filters by role and status, has a text box for name, user name or email, is paged, and remembers its page size.
- **Create and edit:** a dialog or page with name, user name (create only), email and roles (Reader, Editor, Administrator; each role includes the ones below it).
  - **New account:** creating one sets an initial password, shown once.
  - **Email:** validated, and unique ignoring case.
- **Reset password:** sets a new password, shown once with a copy button and a note to change it. It is audited (already true in the API).
- **Deactivate and reactivate:** blocks sign-in and ends the person's sessions without deleting anything.
  - **Not your own account:** an Administrator can't deactivate their own account or remove their own Administrator role.
  - **Not the last Administrator:** the last active Administrator can't be deactivated or lose the role. Both rules are enforced by the API (409, with a clear message).
- **Recent activity:** the person's last 20 audited changes. Each shows when, what (action and kind) and the record, linking to it. The full history screen is sub-project 6.

### 3.3 Lookups (`/admin/lookups/{category}`)
- **The categories:**
  - **System types:** Vended, Developed and Infrastructure.
  - **System classes:** each with its review cycle in days.
  - **Environments.**
  - **Link types:** each with its inverse label.
- **Editing values:** you can add, rename (label only; the code is fixed), reorder and deactivate values.
  - **In use:** a value in use can't be deleted, only deactivated (409 from the API).
  - **Inactive values** stay valid on existing records but aren't offered for new ones.
- **Saving:** the whole category is saved at once. A stale save gets the existing version-conflict 409, and the page says someone else changed it and offers to reload.
- **Review cycles:** changing a class's cycle recalculates review dates, as the API already does.

### 3.4 Settings (`/admin/settings`)
- **Organization name** (new, e.g. "Riverton County IT"). It shows on the sign-in page's legend header, the dashboard's date line and the record plate's top strip, as the samples show. It is also the default for the export theme's organization name.
- **Default review cycle** (days), for records whose class has none.
- **Public address** (the base URL used in email links). Today this is a reminders setting; it moves here and keeps working for reminders.
- **Saving:** the page saves with the settings API's version check. Every change is audited.

### 3.5 API changes
- **Users:**
  - `lastSignInAt` is recorded at sign-in.
  - `GET users/{id}/activity?take=20` (Administrators).
  - The rules against deactivating yourself and against losing the last Administrator.
  - Deactivation ends the person's existing sessions (security stamp).
  - The user list gets text and status filters.
- **Settings:** `organizationName` and `publicAddress`, the latter moved from the reminder settings with a migration of the stored value. `organizationName` is readable by anyone, including the sign-in page, because it isn't sensitive.
- **Audit:** every change is audited by the existing rules.
- **Docs:** OpenAPI, `EndpointProtectionTests`, and the client types regenerated.

### 3.6 Testing
- **API:** roles and the new rules (self, last Administrator, email uniqueness), activity, last sign-in, the moved public address, and the anonymous organization name.
- **Client:** unit tests for every page, its states and the guards.
- **Playwright:**
  - an Administrator creates a user with an email;
  - that user signs in and sees Only mine enabled;
  - a password reset;
  - deactivation blocks sign-in;
  - a lookup value renamed and reordered;
  - the organization name shown on sign-in;
  - axe in light and dark.

### 3.7 Samples approved (2026-10-08)

Michael approved the samples in `docs/design-samples/admin-6a/`. They include these choices beyond §3.1–3.5:
- **Change your password:** "Change your password" is in the account menu for every role. A small new endpoint, `POST me/password` (current and new password, audited), backs it. A reset says "ask them to change it", and this is how they do it.
- **One role choice:** the role picker chooses one role (Reader, Editor or Administrator). VITALS saves it with the roles it includes. Accounts show a role ladder (R E A cells, filled up to the role).
- **Generated passwords:** new accounts and resets get a generated four-part password, such as `tidal-ferry-cobalt-47`, shown once. The user name is suggested from the name (first initial and surname).
- **Suggested email:** for an account without one, the address records already use for that person (owner or contact with the same name) is offered. This needs a small lookup, `GET users/{id}/suggested-email`, for Administrators.
- **What a missing account email means:** reminders go to the addresses on records, so a missing account email only turns off "Only mine" (and the Administrator's own test email). The page says exactly that.
- **Smaller choices:**
  - Reactivating can also set a new password (ticked by default).
  - A non-admin opening `/admin` gets an explanation naming an Administrator.
  - Account pages are at `/admin/users/{userName}`.
  - The public address must be a bare origin. A path is refused, and `http://` gets a warning.
  - The default review cycle is 1–3,650 days.
  - The theme switch stays in the top bar.

## 4. 6b: the template editor (to be designed)

6b covers creating and editing templates:
- sections and fields: type, key, label, help, required, pinned, type settings, and table columns;
- the core fields kept;
- versioning, so saving creates a new version that records can upgrade to through the existing review;
- archiving.

It will be designed with Michael after 6a's samples, with its own samples.
