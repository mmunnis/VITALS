# VITALS sub-project 6: Microsoft Entra ID single sign-on. Design spec

Date: 2026-10-09 · Status: agreed in conversation · Sources:
- `docs/VITALS Build Guide.md` ("Security, access, and sensitive data")
- the Foundation spec, `docs/superpowers/specs/2026-10-03-vitals-foundation-design.md` ("spec 1": §6 roles and `Auth:Mode`, §9 "SSO (6)")
- the multi-server spec (shared data-protection keys)
- the admin screens spec (Users, the Admin area)
- `docs/design-log.md`: linking an external login must be audited before SSO ships (Phase 4a "Next")

## 1. Context

VITALS has local accounts only. `Auth:Mode` exists with `Local | Sso | Hybrid`, but only Local works. Roles (Reader, Editor, Administrator), accounts, emails, audit and the Admin area are complete (PRs #1–#43).

The guide asks for single sign-on with Microsoft Entra ID over OpenID Connect as the long-term goal. The mode must be configurable: local only, SSO only, or hybrid. Local accounts must keep working with no external dependency.

## 2. Decisions made with the product owner (2026-10-09)

| Question | Decision |
|---|---|
| Scope | **Entra ID single sign-on only.** The audit history screen, role refinement and the Windows/SQL Server run are left for later. |
| First Microsoft sign-in | **Only pre-created accounts.** An Administrator creates the account first, and it is matched by email. Anyone else is refused. Nothing is created automatically. |
| Where the settings live | **An Admin "Sign-in" page:** mode, tenant, app, secret and allowed groups. Changes are audited, and configuration can still set them. |
| Where a role comes from | **The role set in VITALS.** Entra only proves who someone is. Groups act as an optional gate (§3.1). |
| Break-glass | **Local Administrators keep a password sign-in in SSO-only mode.** It is reached from a small link, and every use is audited. |

## 3. Design

### 3.1 Sign-in
- **Modes:** `Local`, `Hybrid` and `Sso`, set on the Sign-in page or in configuration.
  - **Local:** password only, as today.
  - **Hybrid:** "Sign in with Microsoft" and the password form.
  - **SSO only:** "Sign in with Microsoft", plus a small "Sign in with a VITALS password" link that only works for **local Administrator** accounts (break-glass).
- **Microsoft sign-in:** OpenID Connect with Entra ID through Microsoft.Identity.Web (or ASP.NET Core's OpenID Connect handler). It uses the authorization code flow with PKCE and requests the `openid profile email` scopes.
- **Group claims:** these are only needed when allowed groups are set. VITALS reads the `groups` claim. If Entra replaces it with an overage indicator, sign-in is refused with an explanation to use group assignment on the app instead. Calling Microsoft Graph is out of scope.
- **Matching an account:**
  - **First Microsoft sign-in:** the account is matched by email, ignoring case. It uses the `email` claim, falling back to `preferred_username`/UPN, against an **existing, active** account. The match is then linked to the person's Entra object ID (`oid` with tenant `tid`), stored with Identity's external logins (`AspNetUserLogins`).
  - **Later sign-ins:** they match on the link, so a changed email doesn't break it.
  - **Audit:** linking and unlinking are audited, so the design log's prerequisite is met.
- **Refused, with a clear message on the sign-in page; nothing is created, and each refusal is logged:**
  - no matching account;
  - a deactivated account;
  - an account already linked to another Entra identity;
  - not in an allowed group (when groups are set);
  - a token from another tenant.
- **Roles and sessions:** roles come from the VITALS account. After sign-in it is the usual VITALS session: the same cookie, the 8-hour sliding timeout, and deactivation ending sessions. Signing out of VITALS does not sign the person out of Microsoft.
- **Return URL:** the existing safe return-URL rules apply across the Microsoft round trip.

### 3.2 The Admin "Sign-in" page (`/admin/sign-in`)
- **The form:**
  - sign-in mode;
  - tenant ID;
  - client ID (application ID);
  - client secret, encrypted at rest with the secret key ring like the SMTP password, never returned, and audited only as "changed";
  - redirect URI, shown read-only and built from the public address, for registering the app in Entra;
  - allowed groups (object IDs with optional display names; empty means any linked account).
- **Test the connection:** checks that the tenant's OpenID metadata can be fetched and the client ID looks right. It does not sign anyone in.
- **Lock-out guard:** switching to SSO only is refused unless at least one active Administrator has a linked Microsoft login (signed in with Microsoft at least once).
- **Configuration override:** `Auth:Mode` and `Auth:Entra:*` in configuration still apply. When set, the page shows them as set by configuration and read-only, as the Reminder settings page does.
- **Changes take effect** without a restart: the OpenID Connect options are rebuilt from the stored settings.

### 3.3 Users page additions
- **Microsoft link:** each account shows "Linked to Microsoft" (with the linked email) or "Not linked".
- **Unlink:** an Administrator can unlink an account, which is audited. It then links again on its next Microsoft sign-in.
- **Filter:** the Users list can filter by linked or not linked.

### 3.4 Multi-server
The OpenID Connect correlation and nonce cookies are protected with the shared data-protection keys (multi-server spec), so the callback works on any server. The callback path is a fixed `/signin-oidc`. Proxy settings already make the redirect URI's scheme and host right behind a load balancer.

### 3.5 Samples first
Direction A samples in `docs/design-samples/sso/` must be approved before the plan:
- the sign-in page (Legend plate) with "Sign in with Microsoft" in Hybrid and in SSO only, and the break-glass link;
- each refusal state;
- the Admin Sign-in page: configured, set by configuration, the test result, and the lock-out refusal;
- the Users list and account page with the Microsoft link.

Michael approved the samples in `docs/design-samples/sso/` on 2026-10-09, with these choices beyond §3.1–3.4:
1. **One refusal for passwords in SSO only:** every refused password sign-in gets the same message, so it never reveals whether the account exists or is an Administrator.
2. **"Use a different Microsoft account"** is offered after a refusal tied to the Microsoft account (no account, deactivated, linked elsewhere, another organization), as the sample shows. The group refusals keep "Sign in with Microsoft": another account wouldn't be in the group either.
3. **Another organization:** the refusal for another tenant's account doesn't show that account's email.
4. **Tenant name:** the OpenID metadata has no tenant name, so VITALS shows the tenant ID, beside a name the Administrator may type.
5. **Small API additions:**
   - the counts on the Sign-in page's status plate (linked accounts, linked Administrators, last Microsoft sign-in, refusals in 7 days);
   - each account's link history, taken from the audit log;
   - how each person last signed in ("With Microsoft" or "With a password").
6. **Unlinking doesn't sign the person out.** The account links again at its next Microsoft sign-in.
7. **Two more sign-in states:** cancelled at Microsoft, and Microsoft not answering.
8. **Client secret expiry:** the help text suggests putting the secret's expiry on the VITALS record for Microsoft Entra ID, so a reminder warns first.
9. **The Administration overview** lists Sign-in under People, next to Users.
10. **The account page's plate** drops 6a's "Records with this email" and "Password" cells, to make room for the Microsoft link details.

## 4. Errors and safety
- **Tokens:** they are validated (issuer, audience, tenant, signature, lifetime) by the standard handler. Only the configured tenant is accepted.
- **No privilege from Entra:** Entra never grants a role, so a compromised group membership can't raise privileges. Groups can only narrow access.
- **Break-glass:** it is limited to accounts with a local password **and** the Administrator role. It is rate-limited and locks out like any password sign-in.
- **The client secret** never appears in responses, logs or audit values.
- **SSO-only mode:** password sign-in for non-administrators is refused with a 403, without revealing whether the account exists.

## 5. Testing
- **API:** a fake OpenID Connect provider inside the tests (signed tokens, metadata) covers:
  - matching by email, linking, and later matching by `oid`;
  - every refusal;
  - another tenant;
  - group gating, including the overage refusal;
  - each mode's password rules, including break-glass;
  - the lock-out guard;
  - the settings page API (secret never returned, audit);
  - unlink;
  - a callback across two servers sharing one database.
- **Client:** unit tests for the sign-in page states, the Sign-in admin page and the Users additions.
- **Playwright:** Microsoft sign-in against the fake provider, a refusal, break-glass in SSO only, and axe in light and dark.
- **Done:** when the plan's own checks pass, with no review rounds and no screenshot sign-off (Michael, 2026-10-05).

## 6. Out of scope
- Creating accounts automatically on first sign-in.
- Roles from Entra groups.
- Microsoft Graph calls (group overage, photos).
- Single sign-out.
- Other identity providers.
- The audit history screen.
- Finer roles.
- The Windows/SQL Server first run.
