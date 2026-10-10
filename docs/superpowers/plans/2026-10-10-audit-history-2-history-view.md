# VITALS 7, plan 2: the History view under a record's plate, with words marked. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** A record's History, on plan 1's `GET records/{id}/history`, as the approved sample `record-history.html` draws it. **Words added and removed** are worked out in the client by a small diff of its own (no package), in long text, rich text (inside its own structure) and short text (choice 3). **Each save in words:** what happened ("Changed Description and Environments", "Viewed the secret Service account"), what it was about by name (linked where it still exists), the kind, and who, as a name, never "you" (choice 14); the browser's name worked out from the user agent recorded, shown above it (choice 5). **The History view** is a second view under the record's plate (Record | History, choice 1) at `/systems/{id}/history` and `/components/{id}/history`, the plate and toolbar kept: the kinds with their counts and the total (choice 2), the person and the dates, all in the address; the saves by day, newest first, with Show more; a save opened shows each field by its label: short values old then new, long and rich text with the words marked and a switch to old and new in full, lists and tables by rows, links by name, secrets as set, cleared or viewed, a template upgrade's version change and fields, and actions in a sentence, each value with a copy button. A new record's one save says nothing else has happened yet (choice 4). It loads when History is first opened.

**Architecture:**
- **Words and saves (Task 1):** `audit/word-diff.ts` (the diff, and marking rich text), `audit/save-view.ts` (a save in words: summary, meta, who, the browser, the day), `audit/save-detail-model.ts` (a save opened: its parts and their rows), `audit/audit.service.ts`; `api/types.ts` names the API's new types; `audit/testing.ts` builds them in tests.
- **The History view (Task 2):** `audit/mark.ts` (the lamps), `save-entry.ts`, `save-days.ts`, `save-detail.ts`, `ledger.ts`, `value-diff.ts`, `rows-diff.ts`, `save-facts.ts` (the parts both logs share); `history/record-views.ts` (Record | History), `history/history-filters.ts`, `history/record-history.ts` (the view); the routes, the record page's `view`, and the sizes in `styles/tokens.css`.

**Tech Stack:** Angular 22 (signals, `resource`, `@defer`), Vitest, as before. No new package.

**Spec:** `docs/superpowers/specs/2026-10-10-vitals-audit-history-design.md`, sections 3.1 and 3.5, and choices 1 to 5 and 14. **Sample (approved by Michael on 2026-10-10):** `docs/design-samples/audit-history/record-history.html`. **Plan 1:** `2026-10-10-audit-history-1-api.md` (Decisions 176 to 182).

**Out of scope here:** the Audit log page and the admin additions (plan 3); undo or restore (spec 6).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| One entry per save: who, when, a summary, the kind and name of what changed; newest first, by day, Show more (spec 3.1) | Tasks 1 and 2, Decision 184 |
| Filters by kind, person and dates, kept in the address (spec 3.1) | Task 2, Decision 184 |
| Opened: each field by its label; short values old then new; long and rich text with words marked and a switch to both in full; lists and tables by rows with cells marked; links by name, linked; secrets set, cleared or revealed by whom; template upgrades; actions in a sentence (spec 3.1) | Tasks 1 and 2, Decisions 183 and 184 |
| Copy buttons on each old and new value; no undo (spec 3.1) | Task 2 |
| Word marking in the client, a small routine, lazily loaded, within the bundle budget (spec 3.5) | Tasks 1 and 2, Decision 183 |
| History is a second view under the plate, at `/systems/{id}/history` (choice 1) | Task 2, Decision 184 |
| Counts by kind and the total (choice 2) | Task 2 |
| Words marked in short text too (choice 3) | Task 1, Decision 183 |
| A new record's one "created" entry with "nothing else yet" (choice 4) | Task 2 |
| The browser's name from the user agent, shown above it (choice 5) | Task 1 |
| Names, never "you" (choice 14) | Task 1 |
| A Reader's History holds only what they may open (spec 4) | plan 1, Task 3 |
| Client unit tests for the History view, the entry detail with each kind of value, word marking (spec 5) | Tasks 1 and 2 |
| Direction A, as the sample; the differences said | Task 2, Decision 186 (plan 3) |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 1 (176 to 182). Plan 3's last task records 176 to 187 in `docs/design-log.md`.

183. **Words marked** (Task 1). `diffWords` is Myers' diff over words (a word keeps its inner hyphens, dots, colons and slashes) and the spaces and punctuation between them; a space between two changes joins them, and an addition or removal slides to where it reads whole. Rich text is marked inside its own structure after it is prepared for the page as the record page prepares it (tags only the old text had are dropped). Short text is marked when the two values share a word and neither is a code; otherwise it shows old then new. *Why:* spec 3.1 and 3.5, choice 3.
184. **The History view** (Task 2). Routes `systems/:id/history` and `components/:id/history` show the record page with `view: 'history'`: the plate and toolbar, Record | History (the count shows once the History view has it), and the view, deferred until first shown. The address keeps `kind`, `person` (a user name, or `vitals`), `from` and `to` (days in the reader's time zone). The newest save opens when the history arrives; Show more adds the next 15 and moves the focus to the first one added. Lists and tables show their rows added, changed and removed (matched by id), each with its cells; a change of one property of one item is a short row; unchanged rows are counted by name. Copy buttons are named by the field and the side, never the value. Sizes the samples use are tokens in `styles/tokens.css`. *Why:* spec 3.1, choices 1, 2 and 4, and the sample.

## Conventions for every task

- Plan 1 comes first, on the same branch (`feature/audit-history`). Plans 1 to 3 are one pull request; "Status at merge", at the end of plan 3, is filled in when it merges.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit (the plans show `Claude Opus 5.5`; put your own).
- The client's tests run in Node with jsdom (`npm test`): a spec that names something not yet written fails the whole run, so a task's "see them fail" step shows the first compile errors.
- `npm run build` must stay free of warnings: the first screen's bundle under 550 kB, each component's styles under 4 kB.
- **Counts at the start** (after plan 1): Email 30, Search 112, Export 191, Core 595, Data 997, Api 1077 tests; the client 1074; Playwright 137.

## File map (created or changed in this plan)

```
client/src/app/api/types.ts                                                         the types (Task 1)
client/src/app/audit/word-diff.ts, save-view.ts, save-detail-model.ts,
  audit.service.ts, testing.ts (new)                                                words and saves (Task 1)
client/src/app/audit/mark.ts, save-entry.ts, save-days.ts, save-detail.ts, ledger.ts,
  value-diff.ts, rows-diff.ts, save-facts.ts (new)                                  the parts both logs share (Task 2)
client/src/app/history/record-views.ts, history-filters.ts, record-history.ts (new) the History view (Task 2)
client/src/app/app.routes.ts, records/record-page.ts, record-page.html,
  records/testing.ts, styles/tokens.css                                             the routes and the record page (Task 2)
client/src/app/**/*.spec.ts                                                         the tests (Tasks 1 and 2)
```

---

### Task 1: Words added and removed, and each save in words

Decision 183. The diff and the marking, a save's summary, meta and who, the browser's name, and a save opened as parts and rows, with the service that fetches a history and a page of the Audit log.

**Files:**
- Create: `client/src/app/audit/word-diff.ts`, `save-view.ts`, `save-detail-model.ts`, `audit.service.ts` (all in `client/src/app/audit/`)
- Modify: `client/src/app/api/types.ts`
- Test: `client/src/app/audit/word-diff.spec.ts`, `save-view.spec.ts`, `save-detail-model.spec.ts`, `testing.ts` (new)

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/audit/save-detail-model.spec.ts`:

~~~~ts
import { type DetailBlock, type LedgerRow, browserName, detailOf } from './save-detail-model';
import { DANA, FEED, GRACE, HARBOR, ROB, SAM, at, auditField, ctx, event, harborChange, label, save } from './testing';

function ledger(blocks: readonly DetailBlock[]): readonly LedgerRow[] {
  const block = blocks.find((b) => b.kind === 'ledger');
  return block?.kind === 'ledger' ? block.rows : [];
}

function sentence(blocks: readonly DetailBlock[]): string {
  const block = blocks.find((b) => b.kind === 'say');
  return block?.kind === 'say' ? block.lines.map((line) => line.map((p) => p.text).join('')).join(' ') : '';
}

function facts(blocks: readonly DetailBlock[]): Record<string, string> {
  const block = blocks.find((b) => b.kind === 'facts');
  return block?.kind === 'facts' ? Object.fromEntries(block.facts.map((f) => [f.label, [f.value.map((p) => p.text).join(''), f.small].filter(Boolean).join(' | ')])) : {};
}

const EDGE = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36 Edg/129.0.2792.79';

describe('save-detail-model', () => {
  it('lays a record’s save out as the sample’s ledger: rich text, a list, short values with words marked, one secret’s expiry', () => {
    const detail = detailOf(harborChange(), ctx(), label);
    const rows = ledger(detail.blocks);

    expect(detail.head).toEqual(['Saved at 14:05:12', '6 fields in one save', 'Labels from Vended System v3']);
    expect(rows.map((r) => r.kind)).toEqual(['rich', 'rows', 'short', 'short', 'short', 'short']);
    const servers = rows[1]!;
    expect(servers.kind === 'rows' && [servers.type, servers.rows.unchanged, servers.rows.lines.map((l) => l.change)]).toEqual([
      'List of servers · 1 added, 1 changed, 1 removed',
      ['hrapp-p01'],
      ['add', 'chg', 'del'],
    ]);
    expect(servers.kind === 'rows' && servers.rows.lines[1]!.cells.map((c) => [c.old ?? null, c.text])).toEqual([
      [null, 'hrapp-p02.corp.riverton.example'],
      ['10.20.4.12', '10.20.4.22'],
      [null, 'App / roster sync'],
      [null, 'Production'],
    ]);
    const contract = rows[2]!;
    expect(contract.kind === 'short' && [contract.path, contract.type, contract.old, contract.new]).toEqual([
      'Vendor',
      'Text',
      { text: 'NW-22-0193', shown: 'NW-22-0193', mono: true },
      { text: 'NW-26-0611', shown: 'NW-26-0611', mono: true },
    ]);
    const count = rows[3]!;
    expect(count.kind === 'short' && [typeof count.old !== 'string' && count.old.shown, typeof count.new !== 'string' && count.new.text]).toEqual(['2,100', '2250']);
    const model = rows[4]!;
    expect(model.kind === 'short' && typeof model.old !== 'string' && model.old.pieces).toEqual([
      { kind: 'same', text: 'Named users, ' },
      { kind: 'del', text: 'annual' },
      { kind: 'same', text: ' subscription' },
    ]);
    const expiry = rows[5]!;
    expect(expiry.kind === 'short' && [expiry.path, expiry.name.map((p) => p.text).join(''), expiry.old, expiry.new]).toEqual([
      'Certificates and secrets › Secrets',
      'svc_harbor_sftp · Expires',
      { text: 'Oct 31, 2026' },
      { text: 'Oct 31, 2027' },
    ]);
  });

  it('lists what a record was created with, and a template upgrade’s version and fields', () => {
    const created = detailOf(
      save(at(9, 2, 10, 14, 55), [
        event({
          entityType: 'Component',
          action: 'create',
          entityId: FEED,
          recordId: FEED,
          what: 'Payroll export feed',
          changes: { name: { new: 'Payroll export feed' }, shortDescription: { new: 'Sends the payroll file.' }, document: { values: { direction: { new: 'Outbound' }, protocol: { new: '' } } } },
          fields: [auditField('direction', 'Direction', 'text', 'Interface'), auditField('protocol', 'Protocol', 'text', 'Interface')],
          template: { id: 't', name: 'Interface', version: 1, fromVersion: null },
        }),
      ]),
      ctx(FEED),
      label,
    );
    expect(created.head).toEqual(['Saved at 10:14:55', 'Created with 3 fields', 'Labels from Interface v1']);
    expect(ledger(created.blocks).map((r) => (r.kind === 'given' ? `${r.name[0]!.text}: ${r.value.text}` : r.kind))).toEqual(['Name: Payroll export feed', 'Description: Sends the payroll file.', 'Direction: Outbound']);

    const upgrade = detailOf(
      save(at(10, 5, 11, 20, 41), [
        event({
          entityType: 'System',
          action: 'upgradeTemplate',
          changes: { templateVersion: { old: 2, new: 3 }, document: { values: { renewalDate: { new: null }, contractRenews: { old: 'June 30, 2027', new: null } } } },
          fields: [auditField('contractRenews', 'Contract renews', 'text', 'Vendor', { inBefore: true }), auditField('renewalDate', 'Renewal date', 'date', 'Vendor', { inAfter: true })],
          template: { id: 't', name: 'Vended System', version: 3, fromVersion: 2 },
        }),
      ]),
      ctx(),
      label,
    );
    expect(upgrade.head).toEqual(['Saved at 11:20:41', 'Template upgrade', 'Labels from Vended System v2 and v3']);
    const [version, renews, renewal] = ledger(upgrade.blocks);
    expect(version).toEqual({ kind: 'version', template: 'Vended System', from: 2, to: 3 });
    expect(renews!.kind === 'short' && [renews!.type, renews!.new]).toEqual(['Text in v2 · not in v3', 'Not in version 3']);
    expect(renewal!.kind === 'short' && [renewal!.type, renewal!.old, renewal!.new]).toEqual(['Date · new in v3', 'Not in version 2', 'Empty']);
  });

  it('seals a secret, and says a reveal, an archive, a review and a link in a sentence', () => {
    const secret = detailOf(save(at(10, 10, 14, 7, 22), [event({ entityType: 'SecretValue', action: 'update', what: 'svc_harbor_sftp', fields: [auditField('secrets', 'Secrets', 'list', 'Certificates and secrets')] })]), ctx(), label);
    expect(secret.head).toEqual(['Saved at 14:07:22', 'Secret value']);
    expect(ledger(secret.blocks)[0]).toMatchObject({ kind: 'sealed', path: 'Certificates and secrets › Secrets', chipText: 'Replaced', type: 'Secret value' });

    const reveal = detailOf(save(at(10, 10, 9, 12, 48), [event({ entityType: 'SecretValue', action: 'reveal', what: 'svc_harbor_sftp' })], DANA), ctx(), label);
    expect(sentence(reveal.blocks)).toBe('Dana Whitfield revealed the value of svc_harbor_sftp on Harbor HR’s page. History records who viewed a secret and when, never the value.');

    const archived = detailOf(save(at(10, 5, 10, 2, 14), [event({ entityType: 'Component', action: 'archive', entityId: FEED, recordId: FEED, what: 'Payroll export feed' })], DANA), ctx(), label);
    expect(sentence(archived.blocks)).toBe('Dana Whitfield archived the component Payroll export feed. Its events stay in this history, and it can be restored from its own page.');
    expect(archived.end).toEqual({ text: 'Open Payroll export feed', link: ['/components', FEED] });

    const review = detailOf(
      save(at(10, 8, 8, 57, 30), [event({ entityType: 'System', action: 'review', changes: { nextReviewDue: { new: '2027-01-06' } } }), event({ entityType: 'Review', action: 'review', changes: { note: { new: 'Contacts checked.' } } })], DANA),
      ctx(),
      label,
    );
    expect(sentence(review.blocks)).toBe('Dana Whitfield marked Harbor HR reviewed. The next review is due Jan 6, 2027.');
    expect(review.blocks[0]!.kind === 'say' && review.blocks[0]!.note).toBe('Contacts checked.');

    const link = detailOf(save(at(10, 8, 13, 15, 9), [event({ entityType: 'Link', action: 'create', changes: { fromRecordId: { new: '0192f3c2-0000-7000-8000-00000000000c' }, toRecordId: { new: HARBOR }, linkTypeCode: { new: 'integrates-with' } } })], SAM), ctx(), label);
    expect(sentence(link.blocks)).toBe('Sam Whitaker added a link on Timekeeping Kiosk: Timekeeping Kiosk integrates with Harbor HR. A link shows under Links on both records, so it is in both histories.');
  });

  it('says an export in facts', () => {
    const exported = detailOf(save(at(10, 9, 16, 20, 5), [event({ entityType: 'System', action: 'export', changes: { summary: 'on-call', format: 'pdf', fileName: 'harbor-hr-on-call.pdf' } })]), ctx(), label);

    expect(exported.head).toEqual(['At 16:20:05']);
    expect(facts(exported.blocks)).toEqual({ What: 'On-call summary | Harbor HR and its components', Format: 'PDF', 'File name': 'harbor-hr-on-call.pdf | The file itself isn’t kept' });
  });

  it('shows a role change as the ladder, and a password reset as sealed with the lockout it ended', () => {
    const roles = detailOf(
      save(at(10, 10, 14, 26, 40), [
        event({ entityType: 'User', entityId: GRACE, recordId: null, area: 'users', action: 'update', what: 'Grace Liu', changes: {} }),
        event({ entityType: 'UserRole', entityId: `${GRACE}/r1`, recordId: null, area: 'users', action: 'delete', changes: { role: { old: 'Reader' } } }),
        event({ entityType: 'UserRole', entityId: `${GRACE}/r2`, recordId: null, area: 'users', action: 'create', changes: { role: { new: 'Editor' } } }),
      ], SAM),
      ctx(null),
      label,
    );
    expect(roles.head).toEqual(['Saved at 14:26:40', 'The account and its roles in one save']);
    expect(roles.end).toEqual({ text: 'Open Grace Liu’s account', link: ['/admin/users', 'gliu'] });
    expect(ledger(roles.blocks)[0]).toMatchObject({ name: [{ text: 'Role' }], old: { text: 'Reader', ladder: 1 }, new: { text: 'Editor', ladder: 2 } });

    const reset = detailOf(
      save(at(10, 10, 12, 10, 5), [event({ entityType: 'User', entityId: ROB, recordId: null, area: 'users', action: 'passwordReset', what: 'Rob Tanaka', changes: { password: { redacted: true }, lockoutEnd: { old: at(10, 10, 12, 7), new: null } } })], SAM),
      ctx(null),
      label,
    );
    const [password, locked] = ledger(reset.blocks);
    expect(password).toMatchObject({ kind: 'sealed', chipText: 'Reset', note: 'Shown once to Sam Whitaker, then never again. The log records only that it changed.' });
    expect(locked).toMatchObject({ name: [{ text: 'Locked out until' }], old: { text: 'Oct 10, 2026 12:07' }, new: { text: 'Not locked' } });
  });

  it('shows a setting in days and a renamed lookup value with its words marked', () => {
    const setting = detailOf(save(at(10, 10, 11, 2, 57), [event({ entityType: 'Setting', entityId: 'DefaultReviewCycleDays', recordId: null, area: 'settings', action: 'update', what: 'Default review cycle', changes: { value: { old: '365', new: '180' } } })]), ctx(null), label);
    expect(ledger(setting.blocks)[0]).toMatchObject({ path: 'Reviews', old: { text: '365 days' }, new: { text: '180 days' } });
    expect(setting.end).toEqual({ text: 'Open Settings', link: ['/admin/settings'] });

    const renamed = detailOf(save(at(10, 10, 10, 47, 12), [event({ entityType: 'LookupValue', entityId: 'l1', recordId: null, area: 'lookups', action: 'update', what: 'Environments: User acceptance testing', changes: { label: { old: 'User acceptance', new: 'User acceptance testing' } } })], SAM), ctx(null), label);
    const row = ledger(renamed.blocks)[0]!;
    expect(row.kind === 'short' && typeof row.new !== 'string' && row.new.pieces).toEqual([
      { kind: 'same', text: 'User acceptance' },
      { kind: 'add', text: ' testing' },
    ]);
  });

  it('says sign-in activity and the clean-up in facts, with the browser’s name', () => {
    const signIn = (action: 'signIn' | 'wrongPassword' | 'lockout' | 'signInRefused' | 'prune', changes: Record<string, unknown>, who: string | null = DANA) =>
      facts(detailOf(save(at(10, 10, 8, 12, 47), [event({ entityType: who ? 'User' : action === 'prune' ? 'AuditLog' : 'SignIn', entityId: who ?? 'js••••', recordId: null, area: 'signIn', action, what: who ? 'Dana Whitfield' : 'js•••• (6 characters)', changes })], who), ctx(null), label).blocks);

    expect(signIn('signIn', { with: 'microsoft', email: 'dana.whitfield@riverton.example', ip: '10.20.31.144', userAgent: EDGE })).toEqual({
      Method: 'Microsoft',
      Account: 'Dana Whitfield | dwhitfield · Editor',
      'Microsoft account': 'dana.whitfield@riverton.example',
      'IP address': '10.20.31.144',
      Browser: 'Edge 129 on Windows',
    });
    expect(signIn('wrongPassword', { with: 'password', typed: 'js', length: 6 }, null)).toMatchObject({ 'Name typed': 'js•••• | 6 characters, no account has this user name', Outcome: 'Refused | Wrong user name or password' });
    expect(signIn('lockout', { with: 'password', failures: 5, until: at(10, 10, 12, 7) })['Outcome']).toBe('Locked until 12:07 | 15 minutes, after 5 wrong passwords in a row');
    expect(signIn('signInRefused', { with: 'microsoft', reason: 'linkedElsewhere', email: 'ana.okafor@riverton.example', objectId: '2b9d6a1f-0000', linkedObjectId: '71ce4b02-0000' })).toMatchObject({
      Outcome: 'Refused | Linked to a different Microsoft account',
      'Microsoft account': 'ana.okafor@riverton.example | Object ID 2b9d6a1f…, not the linked 71ce4b02…',
    });
    expect(signIn('prune', { removed: 412, days: 365, before: at(10, 10, 2, 0), server: 'vitals-app-02' }, null)).toEqual({
      Removed: '412 sign-in events | Sign-ins, sign-outs, wrong passwords, lockouts and refusals',
      'Cut-off': 'Before Oct 10, 2026 | “Keep sign-in activity for” is 365 days',
      'Ran on': 'vitals-app-02 | One server a day, under the clean-up lease',
      'Not touched': 'Changes | Changes to records, templates, accounts, lookups and settings are kept forever',
    });
  });

  it('names browsers from their user agents', () => {
    expect(browserName(EDGE)).toBe('Edge 129 on Windows');
    expect(browserName('Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36')).toBe('Chrome 129 on Windows');
    expect(browserName('Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:131.0) Gecko/20100101 Firefox/131.0')).toBe('Firefox 131 on Windows');
    expect(browserName('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1')).toBe('Safari 18 on iPhone');
    expect(browserName('curl/8.4.0')).toBe('A browser or program');
  });
});
~~~~

Create `client/src/app/audit/save-view.spec.ts`:

~~~~ts
import type { AuditSave } from '../api/types';
import { ACCOUNTS, DANA, ERP, FEED, GRACE, HARBOR, KIOSK, MARCUS, ROB, SAM, at, auditField, ctx, event, harborChange, save } from './testing';
import { type MetaPart, contextOf, listed, localDay, localTime, ordinal, viewOf } from './save-view';

/** A save as a list shows it: its sentence, what it was about, who and its lamp. */
function seen(saved: AuditSave, recordId: string | null = HARBOR) {
  const view = viewOf(saved, ctx(recordId));
  const meta = (part: MetaPart) => (part.kind === 'link' ? `[${part.text}](${part.link?.join('/')})` : part.kind === 'tag' || part.kind === 'area' ? `<${part.text}>` : part.text);
  return { summary: view.summary.map((p) => p.text).join(''), meta: view.meta.map(meta).join(' '), who: view.who, mark: view.mark };
}

describe('save-view', () => {
  it('names the fields a record’s save changed, two and how many more', () => {
    const seenChange = seen(harborChange());

    expect(seenChange.summary).toBe('Changed Long description, Servers and 4 more');
    expect(seenChange.meta).toBe('<System> Harbor HR · 6 fields');
    expect(seenChange.who).toEqual({ kind: 'person', initials: 'ML', name: 'Marcus Lee', sub: 'mlee' });
    expect(seenChange.mark).toBe('update');
  });

  it('says a component’s change with a link to it in its system’s history, and what it is part of in its own', () => {
    const change = save(at(10, 9, 15, 2, 37), [
      event({ entityType: 'Component', action: 'update', entityId: FEED, recordId: FEED, what: 'Payroll export feed', changes: { shortDescription: { old: 'a', new: 'b' } }, fields: [auditField('schedule', 'Schedule', 'text', 'Job')] }),
    ], DANA);

    expect(seen(change).summary).toBe('Changed Description and Schedule');
    expect(seen(change).meta).toBe(`<Component> [Payroll export feed](/components/${FEED}) · 2 fields`);
    expect(seen(change, FEED).meta).toBe('<Component> of Harbor HR · 2 fields');
    expect(seen(change, null).meta).toBe(`<Records> [Payroll export feed](/components/${FEED}/history) · 2 fields`);
  });

  it('says created, upgraded, archived, reviewed and exported records', () => {
    const template = { id: 't', name: 'Interface', version: 1, fromVersion: null };
    expect(seen(save(at(9, 2, 10, 14), [event({ entityType: 'Component', action: 'create', entityId: FEED, recordId: FEED, what: 'Payroll export feed', template })]), FEED)).toMatchObject({
      summary: 'Created Payroll export feed',
      meta: '<Component> of Harbor HR · Interface v1',
      mark: 'create',
    });
    expect(seen(save(at(10, 5, 11, 20), [event({ entityType: 'System', action: 'upgradeTemplate', template: { id: 't', name: 'Vended System', version: 3, fromVersion: 2 } })])).summary).toBe(
      'Upgraded the template to Vended System v3',
    );
    expect(seen(save(at(10, 5, 10, 2), [event({ entityType: 'Component', action: 'archive', entityId: FEED, recordId: FEED, what: 'Payroll export feed' })]))).toMatchObject({ summary: 'Archived Payroll export feed', mark: 'archive' });
    expect(seen(save(at(10, 8, 8, 57), [event({ entityType: 'System', action: 'review', changes: { nextReviewDue: { old: '2026-10-08', new: '2027-01-06' } } }), event({ entityType: 'Review', action: 'review' })], DANA))).toMatchObject({
      summary: 'Marked Harbor HR reviewed',
      meta: '<Review> next due Jan 6, 2027',
      mark: 'review',
    });
    const exported = save(at(10, 9, 16, 20), [event({ entityType: 'System', action: 'export', changes: { summary: 'on-call', format: 'pdf' } })]);
    expect(seen(exported).summary).toBe('Exported the on-call summary as a PDF');
    expect(seen(exported, null)).toMatchObject({ summary: 'Exported Harbor HR’s on-call summary as a PDF', meta: `<Exports> [Harbor HR](/systems/${HARBOR}/history)`, mark: 'export' });
  });

  it('says what hangs off a record: knowledge, files, links, reviews and secrets', () => {
    expect(seen(save(at(10, 10, 8, 40), [event({ entityType: 'KnowledgeEntry', action: 'create', recordId: FEED, what: 'KB-0158 Payroll file rejected' })], DANA))).toMatchObject({
      summary: 'Added KB-0158 Payroll file rejected',
      meta: `<Knowledge entry> on [Payroll export feed](/components/${FEED})`,
    });
    expect(seen(save(at(10, 9, 11, 30), [event({ entityType: 'Attachment', action: 'create', what: 'harbor-architecture-v4.png' })], DANA))).toMatchObject({
      summary: 'Added harbor-architecture-v4.png',
      meta: '<Attachment> Attachments',
    });
    const incoming = save(at(10, 8, 13, 15), [event({ entityType: 'Link', action: 'create', recordId: KIOSK, changes: { fromRecordId: { new: KIOSK }, toRecordId: { new: HARBOR }, linkTypeCode: { new: 'integrates-with' } } })], SAM);
    expect(seen(incoming)).toMatchObject({ summary: 'Linked Timekeeping Kiosk to Harbor HR', meta: `<Link> to Harbor HR, from [Timekeeping Kiosk](/systems/${KIOSK})` });
    const outgoing = save(at(10, 8, 13, 15), [event({ entityType: 'Link', action: 'delete', changes: { fromRecordId: { old: HARBOR }, toRecordId: { old: ERP } } })]);
    expect(seen(outgoing)).toMatchObject({ summary: 'Removed the link from Harbor HR to Riverton ERP', meta: '<Link> from Harbor HR' });
    const secret = (action: 'create' | 'update' | 'delete' | 'reveal') =>
      seen(save(at(10, 10, 14, 7), [event({ entityType: 'SecretValue', action, what: 'svc_harbor_sftp', fields: [auditField('secrets', 'Secrets', 'list', 'Certificates and secrets')] })]));
    expect(secret('update')).toMatchObject({ summary: 'Replaced the value of svc_harbor_sftp', meta: '<Secret> Certificates and secrets › Secrets', mark: 'update' });
    expect(secret('create').summary).toBe('Set the value of svc_harbor_sftp');
    expect(secret('delete').summary).toBe('Cleared the value of svc_harbor_sftp');
    expect(secret('reveal')).toMatchObject({ summary: 'Viewed the value of svc_harbor_sftp', mark: 'reveal' });
  });

  it('says sign-in activity in the Audit log: who, how, and never you', () => {
    const signIn = (changes: Record<string, unknown>, action: 'signIn' | 'signOut' | 'wrongPassword' | 'lockout' | 'signInRefused' = 'signIn', who: string | null = DANA) =>
      seen(save(at(10, 10, 8, 12), [event({ entityType: who ? 'User' : 'SignIn', entityId: who ?? 'js••••', recordId: null, area: 'signIn', action, what: who ? 'Dana Whitfield' : 'js•••• (6 characters)', changes })], who), null);

    expect(signIn({ with: 'microsoft' })).toMatchObject({ summary: 'Signed in with Microsoft', meta: '<Sign-in> [Dana Whitfield](/admin/users/dwhitfield)', mark: 'in' });
    expect(signIn({ with: 'password', mode: 'sso' }).summary).toBe('Signed in with a password while sign-in is SSO only');
    expect(signIn({}, 'signOut')).toMatchObject({ summary: 'Signed out', mark: 'out' });
    expect(signIn({ with: 'password', failures: 4 }, 'wrongPassword')).toMatchObject({ summary: 'Wrong password', meta: '<Sign-in> [Dana Whitfield](/admin/users/dwhitfield) the 4th in a row', mark: 'fail' });
    expect(signIn({ with: 'password', typed: 'js', length: 6 }, 'wrongPassword', null)).toMatchObject({
      summary: 'Wrong password for an unknown user name',
      meta: '<Sign-in> Typed js••••',
      who: { kind: 'nobody', initials: '?', name: 'No account', sub: null },
    });
    expect(signIn({ with: 'password', failures: 5 }, 'lockout').summary).toBe('Locked out after 5 wrong passwords');
    expect(signIn({ with: 'password', already: true }, 'lockout').summary).toBe('Tried to sign in while locked out');
    expect(signIn({ with: 'microsoft', reason: 'linkedElsewhere' }, 'signInRefused').summary).toBe('Microsoft sign-in refused: linked to a different Microsoft account');
    expect(signIn({ with: 'password', reason: 'deactivated' }, 'signInRefused').summary).toBe('Password sign-in refused: the account is deactivated');
  });

  it('says the clean-up as VITALS’ own', () => {
    const prune = seen(save(at(10, 10, 2, 0), [event({ entityType: 'AuditLog', entityId: 'sign-in-activity', recordId: null, area: 'signIn', action: 'prune', what: 'Sign-in activity', changes: { removed: 412, days: 365 } })], null), null);

    expect(prune).toMatchObject({ summary: 'Removed 412 sign-in events older than 365 days', meta: '<Sign-in> Daily clean-up', mark: 'prune' });
    expect(prune.who).toEqual({ kind: 'vitals', initials: 'V', name: 'VITALS', sub: 'daily clean-up' });
  });

  it('says accounts, settings, lookups, templates and downloads in the Audit log', () => {
    const roles = save(at(10, 10, 14, 26), [
      event({ entityType: 'User', entityId: GRACE, recordId: null, area: 'users', action: 'update', what: 'Grace Liu', changes: {} }),
      event({ entityType: 'UserRole', entityId: `${GRACE}/r1`, recordId: null, area: 'users', action: 'delete', what: 'Grace Liu', changes: { role: { old: 'Reader' } } }),
      event({ entityType: 'UserRole', entityId: `${GRACE}/r2`, recordId: null, area: 'users', action: 'create', what: 'Grace Liu', changes: { role: { new: 'Editor' } } }),
    ], SAM);
    expect(seen(roles, null)).toMatchObject({ summary: 'Changed Grace Liu’s role to Editor', meta: '<Users and roles> [Grace Liu](/admin/users/gliu)' });
    expect(seen(save(at(10, 10, 12, 10), [event({ entityType: 'User', entityId: ROB, recordId: null, area: 'users', action: 'passwordReset', what: 'Rob Tanaka' })], SAM), null).summary).toBe('Reset Rob Tanaka’s password');
    expect(seen(save(at(10, 10, 11, 2), [event({ entityType: 'Setting', entityId: 'DefaultReviewCycleDays', recordId: null, area: 'settings', action: 'update', what: 'Default review cycle' })]), null)).toMatchObject({
      summary: 'Changed Default review cycle',
      meta: '<Settings> [Settings](/admin/settings)',
    });
    expect(seen(save(at(10, 10, 10, 47), [event({ entityType: 'LookupValue', entityId: 'l1', recordId: null, area: 'lookups', action: 'update', what: 'Environments: User acceptance testing', changes: { label: { old: 'User acceptance', new: 'User acceptance testing' }, code: 'UAT' } })], SAM), null)).toMatchObject({
      summary: 'Renamed a value in Environments',
      meta: '<Lookups> [Environments](/admin/lookups/environments) UAT',
    });
    expect(seen(save(at(10, 10, 9, 30), [event({ entityType: 'Template', entityId: 'tpl', recordId: null, area: 'templates', action: 'publish', what: 'Interface', changes: { currentVersion: { old: 1, new: 2 } } })], SAM), null)).toMatchObject({
      summary: 'Published Interface v2',
      meta: '<Templates> [Interface](/admin/templates/tpl)',
      mark: 'create',
    });
    expect(seen(save(at(10, 9, 17, 31), [event({ entityType: 'AuditLog', entityId: 'csv', recordId: null, area: 'exports', action: 'export', what: 'The audit log' })]), null).summary).toBe('Downloaded the audit log as CSV');
  });

  it('puts each save on its local day and time', () => {
    const view = viewOf(harborChange(), contextOf({ records: [], accounts: ACCOUNTS }, null));

    expect([view.day, view.time]).toEqual(['2026-10-10', '14:05']);
    expect(localTime(at(10, 10, 14, 5, 12), true)).toBe('14:05:12');
    expect(localDay(new Date(2026, 0, 2))).toBe('2026-01-02');
    expect(view.who.name).toBe('Marcus Lee');
    expect(viewOf(save(at(10, 10, 9, 0), [event({ entityType: 'Setting', area: 'settings', action: 'update', what: 'Organization name' })], MARCUS), ctx(null)).key).toContain(MARCUS);
  });

  it('lists names, ordinals and more', () => {
    expect(listed(['A'])).toBe('A');
    expect(listed(['A', 'B', 'C'])).toBe('A, B and C');
    expect(listed(['A', 'B', 'C', 'D', 'E'])).toBe('A, B and 3 more');
    expect([1, 2, 3, 4, 11, 12, 13, 21, 22].map(ordinal)).toEqual(['1st', '2nd', '3rd', '4th', '11th', '12th', '13th', '21st', '22nd']);
  });
});
~~~~

Create `client/src/app/audit/testing.ts`:

~~~~ts
import type { AuditAccountRef, AuditField, AuditRecordRef, AuditSave, AuditSaveEvent, HistoryPerson, RecordHistory } from '../api/types';
import { type SaveContext, contextOf } from './save-view';

/**
 * Audit history test data, as the samples tell it: Harbor HR and its components at Riverton County IT, on Saturday,
 * October 10, 2026, at 14:32 in the reader's time zone.
 */

export const NOW = new Date(2026, 9, 10, 14, 32);
export const HARBOR = '0192f3a8-5c1e-7b2d-9e44-6a1f0c8d2b13';
export const FEED = '0192f3b1-77d0-7c4e-a1b9-3e5d20f8c6a7';
export const KIOSK = '0192f3c2-0000-7000-8000-00000000000c';
export const ERP = '0192f3c3-0000-7000-8000-00000000000d';
export const MARCUS = '0192e1d4-0000-7000-8000-0000000000a1';
export const DANA = '0192e1d4-0000-7000-8000-0000000000a2';
export const GRACE = '0192e1d4-0000-7000-8000-0000000000a3';
export const ROB = '0192e1d4-0000-7000-8000-0000000000a4';
export const SAM = '0192e1d4-0000-7000-8000-0000000000a5';

/** A moment on a day of the samples, in the reader's time zone. */
export function at(month: number, day: number, hour: number, minute: number, second = 0): string {
  return new Date(2026, month - 1, day, hour, minute, second).toISOString();
}

export const RECORDS: AuditRecordRef[] = [
  { id: HARBOR, kind: 'system', name: 'Harbor HR', systemId: null, systemName: null, isArchived: false },
  { id: FEED, kind: 'component', name: 'Payroll export feed', systemId: HARBOR, systemName: 'Harbor HR', isArchived: false },
  { id: KIOSK, kind: 'system', name: 'Timekeeping Kiosk', systemId: null, systemName: null, isArchived: false },
  { id: ERP, kind: 'system', name: 'Riverton ERP', systemId: null, systemName: null, isArchived: false },
];

export const ACCOUNTS: AuditAccountRef[] = [
  { id: MARCUS, displayName: 'Marcus Lee', userName: 'mlee', email: 'marcus.lee@riverton.example', role: 'Administrator', isActive: true },
  { id: DANA, displayName: 'Dana Whitfield', userName: 'dwhitfield', email: 'dana.whitfield@riverton.example', role: 'Editor', isActive: true },
  { id: GRACE, displayName: 'Grace Liu', userName: 'gliu', email: 'grace.liu@riverton.example', role: 'Editor', isActive: true },
  { id: ROB, displayName: 'Rob Tanaka', userName: 'rtanaka', email: null, role: 'Editor', isActive: true },
  { id: SAM, displayName: 'Sam Whitaker', userName: 'swhitaker', email: 'sam.whitaker@riverton.example', role: 'Administrator', isActive: true },
];

let next = 0;

/** An event, with what it was about by name. */
export function event(overrides: Partial<AuditSaveEvent> & Pick<AuditSaveEvent, 'entityType' | 'action'>): AuditSaveEvent {
  next++;
  return {
    id: `0192ffff-0000-7000-8000-${String(next).padStart(12, '0')}`,
    entityId: HARBOR,
    recordId: HARBOR,
    area: 'records',
    what: 'Harbor HR',
    changes: {},
    fields: [],
    template: null,
    kind: null,
    ...overrides,
  };
}

/** A save by someone (Marcus Lee unless said) at a moment, of some events. */
export function save(when: string, events: AuditSaveEvent[], userId: string | null = MARCUS): AuditSave {
  const account = ACCOUNTS.find((a) => a.id === userId);
  return { at: when, userId, userName: account?.displayName ?? (userId ? 'Someone' : 'System'), events };
}

export function auditField(key: string, label: string, type: string, section: string | null, extra: Partial<AuditField> = {}): AuditField {
  return { key, label, type, section, settings: null, inBefore: false, inAfter: false, ...extra };
}

/** A history page's context (Harbor HR's) or the Audit log's. */
export function ctx(recordId: string | null = HARBOR): SaveContext {
  return contextOf({ records: RECORDS, accounts: ACCOUNTS }, recordId);
}

/** Looks up a lookup's label: environments by name, link types by words. */
export function label(category: string, code: string): string {
  const labels: Record<string, string> = { PRD: 'Production', DEV: 'Development', 'depends-on': 'Depends on', 'integrates-with': 'Integrates with', Vended: 'Vended', A: 'A' };
  return category && labels[code] ? labels[code]! : code;
}

/** The six-field save of the sample: the description, the servers, the contract, the licences and a secret's expiry. */
export function harborChange(): AuditSave {
  return save(at(10, 10, 14, 5, 12), [
    event({
      entityType: 'System',
      action: 'update',
      changes: {
        document: {
          values: {
            longDescription: { old: '<p>Northwind hosts the application.</p>', new: '<p>Northwind hosts the application in its Central US region.</p>' },
            environments: {
              old: [
                { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App / SAML', environment: 'PRD' },
                { id: 's2', host: 'hrapp-p02.corp.riverton.example', ips: ['10.20.4.12'], role: 'App / roster sync', environment: 'PRD' },
                { id: 's3', host: 'hrapp-d01.corp.riverton.example', ips: ['10.40.4.11'], role: 'All roles', environment: 'DEV' },
              ],
              new: [
                { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App / SAML', environment: 'PRD' },
                { id: 's2', host: 'hrapp-p02.corp.riverton.example', ips: ['10.20.4.22'], role: 'App / roster sync', environment: 'PRD' },
                { id: 's4', host: 'hrapp-p03.corp.riverton.example', ips: ['10.20.4.13'], role: 'App / reporting', environment: 'PRD' },
              ],
            },
            contractNumber: { old: 'NW-22-0193', new: 'NW-26-0611' },
            licenseCount: { old: 2100, new: 2250 },
            licenseModel: { old: 'Named users, annual subscription', new: 'Named users, three-year subscription' },
            secrets: {
              old: [{ id: 'k1', name: 'svc_harbor_sftp', expiresOn: '2026-10-31' }],
              new: [{ id: 'k1', name: 'svc_harbor_sftp', expiresOn: '2027-10-31' }],
            },
          },
        },
      },
      fields: [
        auditField('longDescription', 'Long description', 'richText', 'Overview'),
        auditField('environments', 'Servers', 'list', 'Environments', { settings: { itemType: 'server' } }),
        auditField('contractNumber', 'Contract number', 'text', 'Vendor'),
        auditField('licenseCount', 'License count', 'number', 'License and contract'),
        auditField('licenseModel', 'License model', 'text', 'License and contract'),
        auditField('secrets', 'Secrets', 'list', 'Certificates and secrets', { settings: { itemType: 'secret' } }),
      ],
      template: { id: 'tpl-vended', name: 'Vended System', version: 3, fromVersion: null },
    }),
  ]);
}

/** Harbor HR's history, as `GET records/{id}/history` answers it. */
export function history(overrides: Partial<RecordHistory> = {}): RecordHistory {
  const people: HistoryPerson[] = [
    { userId: DANA, name: 'Dana Whitfield', userName: 'dwhitfield' },
    { userId: MARCUS, name: 'Marcus Lee', userName: 'mlee' },
    { userId: null, name: 'VITALS', userName: null },
  ];
  return {
    recordId: HARBOR,
    kind: 'system',
    name: 'Harbor HR',
    total: 214,
    firstAt: new Date(2023, 2, 14, 9, 0).toISOString(),
    kinds: [
      { kind: 'record', saves: 96 },
      { kind: 'components', saves: 61 },
      { kind: 'knowledge', saves: 23 },
      { kind: 'attachments', saves: 9 },
      { kind: 'links', saves: 7 },
      { kind: 'reviews', saves: 11 },
      { kind: 'secrets', saves: 5 },
      { kind: 'exports', saves: 2 },
    ],
    components: 5,
    archivedComponents: 1,
    people,
    saves: [
      save(at(10, 10, 14, 7, 22), [event({ entityType: 'SecretValue', action: 'update', what: 'svc_harbor_sftp', changes: { fieldKey: { new: 'secrets' } }, fields: [auditField('secrets', 'Secrets', 'list', 'Certificates and secrets')], kind: 'secrets' })]),
      harborChange(),
      save(at(10, 9, 16, 20, 5), [event({ entityType: 'System', action: 'export', changes: { summary: 'on-call', format: 'pdf', fileName: 'harbor-hr-on-call-2026-10-09.pdf' }, kind: 'exports' })]),
    ],
    matching: 214,
    next: at(10, 9, 16, 20, 5),
    records: RECORDS,
    accounts: ACCOUNTS,
    ...overrides,
  };
}
~~~~

Create `client/src/app/audit/word-diff.spec.ts`:

~~~~ts
import { diff, diffWords, markHtml, sharesWords, tokens } from './word-diff';

describe('word-diff', () => {
  it('keeps hyphens, dots, colons and slashes inside a word', () => {
    expect(tokens('three-year 10.20.4.12 at 01:30, kv/apps/harbor.')).toEqual(['three-year', ' ', '10.20.4.12', ' ', 'at', ' ', '01:30', ',', ' ', 'kv/apps/harbor', '.']);
  });

  it('finds the shortest edit between two lists', () => {
    expect(diff(['a', 'b', 'c', 'd'], ['a', 'c', 'd', 'e'])).toEqual([
      { kind: 'same', items: ['a'] },
      { kind: 'del', items: ['b'] },
      { kind: 'same', items: ['c', 'd'] },
      { kind: 'add', items: ['e'] },
    ]);
    expect(diff([], [])).toEqual([]);
    expect(diff(['x'], [])).toEqual([{ kind: 'del', items: ['x'] }]);
  });

  it('marks a changed word, a changed time and a removed word as the samples do', () => {
    expect(diffWords('Named users, annual subscription', 'Named users, three-year subscription')).toEqual([
      { kind: 'same', text: 'Named users, ' },
      { kind: 'del', text: 'annual' },
      { kind: 'add', text: 'three-year' },
      { kind: 'same', text: ' subscription' },
    ]);
    expect(diffWords('Daily at 01:30', 'Daily at 02:15')).toEqual([
      { kind: 'same', text: 'Daily at ' },
      { kind: 'del', text: '01:30' },
      { kind: 'add', text: '02:15' },
    ]);
    expect(diffWords('these three components', 'these components')).toEqual([
      { kind: 'same', text: 'these ' },
      { kind: 'del', text: 'three ' },
      { kind: 'same', text: 'components' },
    ]);
  });

  it('joins neighbouring changes into one removal and one addition', () => {
    expect(diffWords('annual subscription renewed', 'three-year plan renewed')).toEqual([
      { kind: 'del', text: 'annual subscription' },
      { kind: 'add', text: 'three-year plan' },
      { kind: 'same', text: ' renewed' },
    ]);
  });

  it('says whether two values share a word, so unrelated ones are shown side by side unmarked', () => {
    expect(sharesWords(diffWords('Daily at 01:30', 'Daily at 02:15'))).toBe(true);
    expect(sharesWords(diffWords('Outbound', 'Inbound'))).toBe(false);
  });

  it('marks rich text inside its own structure, a new paragraph whole', () => {
    expect(markHtml('<p>Most are posted at status.example.</p>', '<p>Most are posted at status.example.</p><p>Check it before calling.</p>')).toBe(
      '<p>Most are posted at status.example.</p><p><ins>Check it before calling.</ins></p>',
    );
    expect(markHtml('<p>Most involve these three components. See status.example.</p>', '<p>Most involve these components. See status.example; check it first.</p>')).toBe(
      '<p>Most involve these <del>three </del>components. See status.example<ins>; check it first</ins>.</p>',
    );
  });

  it('keeps the new text’s tags, drops tags only the old text had, and leaves entities as they were', () => {
    expect(markHtml('<p>Use <strong>A</strong> &amp; B.</p>', '<p>Use A &amp; B.</p>')).toBe('<p>Use A &amp; B.</p>');
    expect(markHtml('<p>Use A.</p>', '<p>Use <strong>B</strong>.</p>')).toBe('<p>Use <del>A</del><strong><ins>B</ins></strong>.</p>');
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include 'src/app/audit/*.spec.ts' 2>&1 | grep -oE "TS[0-9]+: [^[]+" | sort -u | head -3)
~~~~

Expected:

~~~~text
TS2305: Module '"../api/types"' has no exported member 'AuditAccountRef'.
TS2305: Module '"../api/types"' has no exported member 'AuditField'.
TS2305: Module '"../api/types"' has no exported member 'AuditRecordRef'.
~~~~

- [ ] **Step 3: The types, the diff, a save in words and opened**

In `client/src/app/api/types.ts`, replace:

~~~~ts

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

with:

~~~~ts

/** The audit history (sub-project 7): saves (the events of one SaveChanges), a record's history, the Audit log. */
export type AuditAction = Schemas['AuditAction'];
export type AuditArea = Schemas['AuditArea'];
export type AuditSave = Schemas['AuditSaveResponse'];
export type AuditSaveEvent = Schemas['AuditSaveEventResponse'];
export type AuditField = Schemas['AuditFieldResponse'];
export type AuditRecordRef = Schemas['AuditRecordRefResponse'];
export type AuditAccountRef = Schemas['AuditAccountRefResponse'];
export type AuditSaves = Schemas['AuditSavesResponse'];
export type HistoryKind = Schemas['HistoryKind'];
export type HistoryPerson = Schemas['HistoryPersonResponse'];
export type RecordHistory = Schemas['RecordHistoryResponse'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
~~~~

Create `client/src/app/audit/audit.service.ts`:

~~~~ts
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type AuditSaves, apiBase, type RecordHistory } from '../api/types';

/** Query parameters, each a value or a list (repeated in the address); empty ones are left out. */
export type AuditParams = Readonly<Record<string, string | number | readonly string[] | null | undefined>>;

function params(values: AuditParams): Record<string, string | readonly string[]> {
  const out: Record<string, string | readonly string[]> = {};
  for (const [key, value] of Object.entries(values)) {
    if (value === null || value === undefined || value === '' || (Array.isArray(value) && value.length === 0)) {
      continue;
    }

    out[key] = typeof value === 'number' ? String(value) : (value as string | readonly string[]);
  }

  return out;
}

/**
 * Reading the audit history (sub-project 7): a record's history (`GET records/{id}/history`, for everyone who can read
 * the record) and the Audit log's saves (`GET audit/saves`, Administrators), a page at a time.
 */
@Injectable({ providedIn: 'root' })
export class AuditService {
  private readonly http = inject(HttpClient);

  /** A page of a system's or component's history. */
  history(recordId: string, query: AuditParams): Promise<RecordHistory> {
    return firstValueFrom(this.http.get<RecordHistory>(`${apiBase}/records/${encodeURIComponent(recordId)}/history`, { params: params(query) }));
  }

  /** A page of the Audit log. */
  saves(query: AuditParams): Promise<AuditSaves> {
    return firstValueFrom(this.http.get<AuditSaves>(`${apiBase}/audit/saves`, { params: params(query) }));
  }
}
~~~~

Create `client/src/app/audit/save-detail-model.ts`:

~~~~ts
import type { AuditField, AuditSave, AuditSaveEvent } from '../api/types';
import { type Piece, diffWords, sharesWords } from './word-diff';
import {
  type Part,
  REFUSALS,
  RECORD_COLUMNS,
  type SaveContext,
  formatDayOf,
  highest,
  listed,
  localTime,
  ordinal,
  plural,
  recordLink,
  settingsPage,
  textOf,
  typeWords,
  valueOf,
  whoOf,
} from './save-view';

/**
 * What an opened save shows (the audit history spec, 3.1 and 3.2): a head line, then a ledger of each changed field by
 * its label, before and after; a sentence for an action (archive, review, a file, a link, a reveal); or a few facts
 * (sign-in activity, an export, the clean-up). Values are plain text here; the components mark words and copy them.
 */

/** A value in the ledger: its text (what Copy copies), how it reads, and words marked against the other side. */
export interface LedgerValue {
  readonly text: string;
  readonly shown?: string;
  readonly pieces?: readonly Piece[];
  readonly mono?: boolean;
  readonly html?: string;
  readonly sub?: string;
  /** A role, drawn as its ladder: 1 Reader, 2 Editor, 3 Administrator. */
  readonly ladder?: number;
}

export interface RowsCell {
  readonly text: string;
  readonly old?: string;
  readonly mono?: boolean;
  readonly same?: boolean;
}

export interface RowsLine {
  readonly change: 'add' | 'chg' | 'del';
  readonly cells: readonly RowsCell[];
  readonly copy: string;
}

/** A list or table: the rows added, changed and removed, and the ones that didn't change. */
export interface RowsChange {
  readonly columns: readonly { readonly key: string; readonly label: string }[];
  readonly lines: readonly RowsLine[];
  readonly unchanged: readonly string[];
  readonly noun: string;
  readonly nouns: string;
}

export type LedgerRow =
  | { readonly kind: 'short'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly old: LedgerValue | string; readonly new: LedgerValue | string }
  | { readonly kind: 'given'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly value: LedgerValue }
  | { readonly kind: 'rich'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly old: string; readonly new: string; readonly html: boolean; readonly id: string }
  | { readonly kind: 'rows'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly rows: RowsChange }
  | { readonly kind: 'sealed'; readonly path: string | null; readonly name: readonly Part[]; readonly type: string; readonly chip: 'add' | 'mod' | 'del'; readonly chipText: string; readonly note: string }
  | { readonly kind: 'version'; readonly template: string; readonly from: number; readonly to: number };

export interface Fact {
  readonly label: string;
  readonly value: readonly Part[];
  readonly small?: string;
  readonly bad?: boolean;
  readonly span?: 2 | 3;
  readonly copy?: string;
  readonly method?: 'microsoft' | 'password';
  readonly link?: readonly string[];
  readonly typed?: boolean;
  readonly userAgent?: string;
}

/** A sentence: words, some bold (a name), some links. */
export interface SayPart {
  readonly text: string;
  readonly bold?: boolean;
  readonly mono?: boolean;
  readonly link?: readonly string[];
}

export type DetailBlock =
  | { readonly kind: 'ledger'; readonly created: boolean; readonly caption: string; readonly rows: readonly LedgerRow[] }
  | { readonly kind: 'say'; readonly lines: readonly (readonly SayPart[])[]; readonly note: string | null }
  | { readonly kind: 'facts'; readonly facts: readonly Fact[] }
  | { readonly kind: 'help'; readonly text: string };

export interface DetailModel {
  readonly head: readonly string[];
  readonly end: { readonly text: string; readonly link: readonly string[] } | null;
  readonly blocks: readonly DetailBlock[];
}

/** Looks up a lookup's label by its list and code (the record page's lookups), or says the code. */
export type LookupLabel = (category: string, code: string) => string;

type Json = Readonly<Record<string, unknown>>;

const BOOKKEEPING = new Set(['id', 'templateId', 'templateVersion', 'isArchived', 'archiveBatchId', 'lastReviewedBy', 'systemId', 'document', 'kind', 'discriminator']);

function asObject(value: unknown): Json | null {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as Json) : null;
}

function pairOf(changes: Json, key: string): { readonly old: unknown; readonly new: unknown; readonly hasOld: boolean; readonly hasNew: boolean } {
  const pair = asObject(changes[key]) ?? {};
  return { old: pair['old'], new: pair['new'], hasOld: 'old' in pair, hasNew: 'new' in pair };
}

const MONO = /^[^\s]*[\d_./:@-][^\s]*$/;

/** A value of a field type as text. */
export function plainOf(value: unknown, type: string, label: LookupLabel): string {
  if (value === null || value === undefined || value === '') {
    return '';
  }

  if (typeof value === 'string') {
    if (type === 'date' && /^\d{4}-\d{2}-\d{2}/.test(value)) {
      return formatDayOf(value);
    }

    if (type === 'richText') {
      return textOfHtml(value);
    }

    return value;
  }

  if (typeof value === 'number') {
    return value.toLocaleString('en-US');
  }

  if (typeof value === 'boolean') {
    return value ? 'Yes' : 'No';
  }

  if (Array.isArray(value)) {
    return value.map((item) => plainOf(item, type === 'list' ? 'text' : type, label)).filter(Boolean).join(', ');
  }

  const object = value as Json;
  for (const key of ['name', 'subject', 'host', 'id', 'title', 'label']) {
    if (typeof object[key] === 'string' && object[key]) {
      return object[key] as string;
    }
  }

  if (typeof object['environment'] === 'string') {
    return label('Environment', object['environment']);
  }

  return JSON.stringify(value);
}

/** Rich text as plain text: paragraphs on their own lines. */
export function textOfHtml(html: string): string {
  const doc = new DOMParser().parseFromString(html.replace(/<\/(p|li|h[1-6]|div|pre|blockquote)>|<br\s*\/?>/gi, '$&\n'), 'text/html');
  return (doc.body.textContent ?? '').replace(/\n{3,}/g, '\n\n').trim();
}

/** A short value, marked against the other side when they share words (choice 3). */
function ledgerValue(value: unknown, other: unknown, type: string, label: LookupLabel, side: 'old' | 'new'): LedgerValue {
  const text = plainOf(value, type, label);
  const otherText = plainOf(other, type, label);
  const mono = ['hostName', 'ipAddress', 'url'].includes(type) || (type === 'text' && MONO.test(text));
  if (type === 'text' && !mono && text && otherText && text !== otherText) {
    const pieces = diffWords(side === 'old' ? text : otherText, side === 'old' ? otherText : text);
    if (sharesWords(pieces)) {
      return { text, pieces: pieces.filter((p) => p.kind === 'same' || (side === 'old' ? p.kind === 'del' : p.kind === 'add')) };
    }
  }

  return { text: typeof value === 'number' ? String(value) : typeof value === 'string' ? value : text, shown: text, mono };
}

/** The item types of lists, by the columns a change of rows shows. */
const ITEM_COLUMNS: Readonly<Record<string, readonly { key: string; label: string; mono?: boolean }[]>> = {
  server: [
    { key: 'host', label: 'Host', mono: true },
    { key: 'ips', label: 'IP addresses', mono: true },
    { key: 'role', label: 'Role' },
    { key: 'environment', label: 'Environment' },
  ],
  contact: [
    { key: 'name', label: 'Name' },
    { key: 'role', label: 'Role' },
    { key: 'phone', label: 'Phone', mono: true },
    { key: 'isInternal', label: 'Internal or external' },
  ],
  secret: [
    { key: 'name', label: 'Name', mono: true },
    { key: 'usedBy', label: 'Used by' },
    { key: 'location', label: 'Location' },
    { key: 'owner', label: 'Owner' },
    { key: 'expiresOn', label: 'Expires' },
  ],
  certificate: [
    { key: 'subject', label: 'Subject', mono: true },
    { key: 'issuer', label: 'Issuer' },
    { key: 'thumbprint', label: 'Thumbprint', mono: true },
    { key: 'expiresOn', label: 'Expires' },
  ],
};

const ITEM_NOUNS: Readonly<Record<string, [string, string]>> = {
  server: ['server', 'servers'],
  contact: ['contact', 'contacts'],
  secret: ['secret', 'secrets'],
  certificate: ['certificate', 'certificates'],
};

function cellText(key: string, value: unknown, label: LookupLabel): string {
  if (key === 'environment' && typeof value === 'string') {
    return label('Environment', value);
  }

  if (key === 'isInternal') {
    return value === true ? 'Internal' : value === false ? 'External' : '';
  }

  if (key === 'expiresOn' && typeof value === 'string') {
    return formatDayOf(value);
  }

  if (Array.isArray(value)) {
    return value.map((v) => (typeof v === 'string' ? v : JSON.stringify(v))).join(', ');
  }

  return value === null || value === undefined ? '' : typeof value === 'string' ? value : typeof value === 'boolean' ? (value ? 'Yes' : 'No') : String(value);
}

/** The rows of a list or table, matched by their ids (or their place when they have none). */
export function rowsChange(field: AuditField, before: unknown, after: unknown, label: LookupLabel): RowsChange {
  const settings = (field.settings ?? {}) as Json;
  const single = field.type !== 'list' && field.type !== 'table';
  const itemType = single ? field.type : typeof settings['itemType'] === 'string' ? (settings['itemType'] as string) : 'text';
  const tableColumns = Array.isArray(settings['columns'])
    ? (settings['columns'] as Json[]).filter((c) => typeof c?.['key'] === 'string').map((c) => ({ key: c['key'] as string, label: (c['label'] as string) ?? (c['key'] as string) }))
    : [];
  const columns = field.type === 'table' ? tableColumns : (ITEM_COLUMNS[itemType] ?? [{ key: '', label: 'Value' }]);
  const items = (value: unknown): unknown[] => (single ? (value === null || value === undefined ? [] : [value]) : Array.isArray(value) ? value : []);
  const idOf = (item: unknown, index: number) => (asObject(item) && typeof asObject(item)!['id'] === 'string' ? (asObject(item)!['id'] as string) : typeof item === 'string' ? `v:${item}` : `i:${index}`);
  const old = new Map(items(before).map((item, i) => [idOf(item, i), item]));
  const now = new Map(items(after).map((item, i) => [idOf(item, i), item]));
  const cell = (item: unknown, key: string) => cellText(key, key ? asObject(item)?.[key] : item, label);
  const first = (item: unknown) => cell(item, columns[0]?.key ?? '');
  const copy = (item: unknown) => columns.map((c) => cell(item, c.key)).join('\t');
  const lines: RowsLine[] = [];
  const unchanged: string[] = [];
  for (const [id, item] of now) {
    const was = old.get(id);
    if (was === undefined) {
      lines.push({ change: 'add', cells: columns.map((c) => ({ text: cell(item, c.key), mono: 'mono' in c ? !!c.mono : false })), copy: copy(item) });
    } else if (JSON.stringify(was) !== JSON.stringify(item)) {
      lines.push({
        change: 'chg',
        cells: columns.map((c, i) => {
          const a = cell(was, c.key);
          const b = cell(item, c.key);
          return a === b ? { text: b, same: i > 0, mono: 'mono' in c ? !!c.mono : false } : { text: b, old: a, mono: 'mono' in c ? !!c.mono : false };
        }),
        copy: copy(item),
      });
    } else {
      // A server by its host's first name ("hrapp-p01"), as people say it.
      unchanged.push(itemType === 'server' ? first(item).split('.')[0]! : first(item));
    }
  }

  for (const [id, item] of old) {
    if (!now.has(id)) {
      lines.push({ change: 'del', cells: columns.map((c) => ({ text: cell(item, c.key), mono: 'mono' in c ? !!c.mono : false })), copy: copy(item) });
    }
  }

  // Added first, then changed, then removed, as the sample lists them.
  const order = { add: 0, chg: 1, del: 2 };
  lines.sort((a, b) => order[a.change] - order[b.change]);
  const [noun, nouns] = ITEM_NOUNS[itemType] ?? (field.type === 'table' ? ['row', 'rows'] : ['entry', 'entries']);
  return { columns, lines, unchanged, noun, nouns };
}

/** "1 added, 1 changed, 1 removed". */
export function rowsSummary(rows: RowsChange): string {
  const count = (change: RowsLine['change']) => rows.lines.filter((l) => l.change === change).length;
  return [count('add') ? `${count('add')} added` : '', count('chg') ? `${count('chg')} changed` : '', count('del') ? `${count('del')} removed` : ''].filter(Boolean).join(', ');
}

const COMPOSITE = new Set(['list', 'table', 'secret', 'certificate', 'contact', 'server']);

/** A document field's row in the ledger, by its type. */
function fieldRow(field: AuditField, pair: Json, label: LookupLabel, id: string, created: boolean, versions?: { from: number; to: number }): LedgerRow | null {
  const path = field.section ?? null;
  const name: Part[] = [{ text: field.label }];
  const before = pair['old'];
  const after = pair['new'];
  let type = typeWords(field.type, field.settings as Json | null);
  if (versions) {
    type = !field.inBefore ? `${type} · new in v${versions.to}` : !field.inAfter ? `${type} in v${versions.from} · not in v${versions.to}` : type;
  }

  if (created) {
    if (after === null || after === undefined || after === '' || (Array.isArray(after) && after.length === 0)) {
      return null;
    }

    return field.type === 'richText'
      ? { kind: 'given', path, name, type, value: { text: textOfHtml(after as string), html: after as string } }
      : { kind: 'given', path, name, type, value: { text: plainOf(after, field.type, label), mono: ['hostName', 'ipAddress', 'url'].includes(field.type) } };
  }

  if (field.type === 'richText' || (field.type === 'text' && /\n/.test(`${before ?? ''}${after ?? ''}`))) {
    if (typeof before === 'string' && typeof after === 'string' && before && after) {
      return { kind: 'rich', path, name, type, old: before, new: after, html: field.type === 'richText', id };
    }
  }

  if (COMPOSITE.has(field.type)) {
    const rows = rowsChange(field, before, after, label);
    // One property of one item changed: said as a short row ("svc_harbor_sftp · Expires").
    const changed = rows.lines.filter((l) => l.change === 'chg');
    if (rows.lines.length === 1 && changed.length === 1 && changed[0]!.cells.filter((c) => c.old !== undefined).length === 1 && field.type !== 'table') {
      const index = changed[0]!.cells.findIndex((c) => c.old !== undefined);
      const cell = changed[0]!.cells[index]!;
      const itemName = changed[0]!.cells[0]!.text;
      return {
        kind: 'short',
        path: [path, field.label].filter(Boolean).join(' › '),
        name: [{ text: itemName, mono: true }, { text: ` · ${rows.columns[index]!.label}` }],
        type: rows.columns[index]!.key === 'expiresOn' ? 'Date' : 'Text',
        old: { text: cell.old ?? '' },
        new: { text: cell.text },
      };
    }

    const summary = rowsSummary(rows);
    return { kind: 'rows', path, name, type: summary ? `${type} · ${summary}` : type, rows };
  }

  const absentBefore = versions && !field.inBefore ? `Not in version ${versions.from}` : 'Empty';
  const absentAfter = versions && !field.inAfter ? `Not in version ${versions.to}` : 'Empty';
  const has = (v: unknown) => v !== null && v !== undefined && v !== '';
  return {
    kind: 'short',
    path,
    name,
    type,
    old: has(before) ? ledgerValue(before, after, field.type, label, 'old') : absentBefore,
    new: has(after) ? ledgerValue(after, before, field.type, label, 'new') : absentAfter,
  };
}

/** A record's own column (name, description, type, class, owner) as a row. */
function columnRow(key: string, pair: Json, label: LookupLabel, ctx: SaveContext, created: boolean): LedgerRow | null {
  const name: Part[] = [{ text: RECORD_COLUMNS[key] ?? key }];
  const show = (value: unknown): unknown =>
    key === 'typeCode' && typeof value === 'string' ? label('SystemType', value)
    : key === 'classCode' && typeof value === 'string' ? label('SystemClass', value)
    : key === 'parentComponentId' && typeof value === 'string' ? (ctx.records.get(value)?.name ?? 'Another component')
    : key === 'aliases' && Array.isArray(value) ? value.join(', ')
    : value;
  const type = key === 'nextReviewDue' ? 'date' : 'text';
  const before = show(pair['old']);
  const after = show(pair['new']);
  if (created) {
    return after === null || after === undefined || after === '' ? null : { kind: 'given', path: null, name, type: 'Text', value: { text: plainOf(after, type, label) } };
  }

  const has = (v: unknown) => v !== null && v !== undefined && v !== '';
  return {
    kind: 'short',
    path: null,
    name,
    type: type === 'date' ? 'Date' : 'Text',
    old: has(before) ? ledgerValue(before, after, type, label, 'old') : 'Empty',
    new: has(after) ? ledgerValue(after, before, type, label, 'new') : 'Empty',
  };
}

const SETTING_PATHS: Readonly<Record<string, string>> = {
  OrganizationName: 'Organization',
  DefaultReviewCycleDays: 'Reviews',
  PublicAddress: 'Email links',
  ExpiryReminderWindows: 'Reminders',
  SignInRetentionDays: 'Audit log',
};

function settingValue(key: string, json: unknown): string {
  if (typeof json !== 'string') {
    return '';
  }

  let value: unknown;
  try {
    value = JSON.parse(json);
  } catch {
    return json;
  }

  if (typeof value === 'number' && /Days$/.test(key)) {
    return plural(value, 'day');
  }

  if (Array.isArray(value) && key === 'ExpiryReminderWindows') {
    return `${listed(value.map(String)).replace(/ and \d+ more$/, '')} days`;
  }

  return typeof value === 'string' ? value : typeof value === 'number' ? value.toLocaleString('en-US') : JSON.stringify(value);
}

/** The detail of a save. */
export function detailOf(save: AuditSave, ctx: SaveContext, label: LookupLabel): DetailModel {
  const e = save.events[0]!;
  const changes = e.changes as Json;
  const saved = `Saved at ${localTime(save.at, true)}`;
  const at = `At ${localTime(save.at, true)}`;
  const who = whoOf(save, ctx).name;
  const subject = e.recordId ? (ctx.records.get(e.recordId) ?? null) : null;
  const historyLink = (): DetailModel['end'] =>
    ctx.mode === 'log' && subject ? { text: `See it in ${subject.name}’s history`, link: recordLink(subject, true) } : null;

  if (['signIn', 'signOut', 'wrongPassword', 'lockout', 'signInRefused', 'prune'].includes(e.action)) {
    return { head: [at], end: null, blocks: [{ kind: 'facts', facts: signInFacts(e, changes, ctx) }] };
  }

  if (e.entityType === 'AuditLog') {
    const filters = asObject(changes['filters']) ?? {};
    const words = Object.entries(filters).map(([k, v]) => `${k}: ${Array.isArray(v) ? v.join(', ') : String(v)}`);
    return {
      head: [at],
      end: null,
      blocks: [
        {
          kind: 'facts',
          facts: [
            { label: 'Filters', value: [{ text: words.length > 0 ? words.join(' · ') : 'Everything' }] },
            { label: 'Rows', value: [{ text: typeof changes['rows'] === 'number' ? changes['rows'].toLocaleString('en-US') : '0' }], small: 'One per changed field' },
            { label: 'File name', value: [{ text: textOf(changes, 'fileName') ?? '', mono: true }], copy: textOf(changes, 'fileName') ?? '', small: 'The file itself isn’t kept' },
          ],
        },
      ],
    };
  }

  switch (e.area) {
    case 'users':
      return usersDetail(save, ctx, saved);
    case 'settings':
      return settingsDetail(save, saved);
    case 'lookups':
      return lookupsDetail(save, saved);
    case 'templates':
      return templatesDetail(save, saved);
    default:
      break;
  }

  switch (e.entityType) {
    case 'System':
    case 'Component':
      return recordDetail(save, e, changes, ctx, label, saved, at, who, historyLink());
    case 'SecretValue': {
      const field = e.fields[0];
      const name: Part[] = [{ text: e.what, mono: !/\s/.test(e.what) }];
      const path = field ? [field.section, field.label].filter(Boolean).join(' › ') : null;
      if (e.action === 'reveal') {
        return {
          head: [at],
          end: historyLink(),
          blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ' revealed the value of ' }, { text: e.what, mono: true }, { text: ` on ${subject?.name ?? 'the record'}’s page. ${ctx.mode === 'log' ? 'The log' : 'History'} records who viewed a secret and when, never the value.` }]], note: null }],
        };
      }

      const cleared = e.action === 'delete';
      const note = cleared
        ? `The value is no longer stored in VITALS. ${ctx.mode === 'log' ? 'The log' : 'History'} never held it.`
        : ctx.mode === 'log'
          ? 'Secret values are encrypted. The log records only that one was set, replaced, cleared or viewed: never the value, here or in the CSV.'
          : 'Secret values are encrypted. History records only that one was set, replaced, cleared or viewed, and by whom: there is no old or new value to show or copy.';
      return {
        head: [saved, 'Secret value'],
        end: historyLink(),
        blocks: [
          {
            kind: 'ledger',
            created: false,
            caption: 'The secret value that changed',
            rows: [{ kind: 'sealed', path, name, type: 'Secret value', chip: e.action === 'create' ? 'add' : cleared ? 'del' : 'mod', chipText: e.action === 'create' ? 'Set' : cleared ? 'Cleared' : 'Replaced', note }],
          },
        ],
      };
    }

    case 'KnowledgeEntry': {
      const end = ctx.mode === 'history' ? { text: `Open ${e.what.split(' ')[0]}`, link: ['/knowledge', e.entityId] } : historyLink();
      if (e.action === 'delete') {
        return { head: [at], end: historyLink(), blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` deleted the knowledge entry ${e.what}${subject ? ` from ${subject.name}` : ''}.` }]], note: null }] };
      }

      const rows = (['title', 'symptoms', 'cause', 'solution', 'tags'] as const)
        .filter((key) => key in changes)
        .map((key) => {
          const field: AuditField = { key, label: key[0]!.toUpperCase() + key.slice(1), section: null, type: key === 'solution' ? 'richText' : key === 'tags' ? 'list' : key === 'title' ? 'text' : 'text', settings: key === 'tags' ? { itemType: 'text' } : null, inBefore: true, inAfter: true };
          return fieldRow(field, asObject(changes[key]) ?? {}, label, `${e.id}-${key}`, e.action === 'create');
        })
        .filter((row): row is LedgerRow => row !== null);
      return {
        head: [saved, e.action === 'create' ? `Created with ${plural(rows.length, 'field')}` : plural(rows.length, 'field'), ...(subject && ctx.mode === 'history' && subject.id !== ctx.recordId ? [`on ${subject.name}`] : [])],
        end,
        blocks: [{ kind: 'ledger', created: e.action === 'create', caption: e.action === 'create' ? `${e.what.split(' ')[0]} as it was created` : 'The fields this save changed, before and after', rows }],
      };
    }

    case 'Attachment': {
      const type = textOf(changes, 'contentType');
      const size = valueOf(changes, 'sizeBytes');
      const facts = [type ? type.split('/').at(-1)!.toUpperCase().replace('PLAIN', 'TEXT') : null, typeof size === 'number' ? size < 1024 ? `${size} bytes` : size < 1024 * 1024 ? `${Math.round(size / 1024)} KB` : `${(size / 1024 / 1024).toFixed(1)} MB` : null].filter(Boolean).join(', ');
      const verb = e.action === 'create' ? 'added' : e.action === 'delete' ? 'deleted' : 'changed';
      return {
        head: [at],
        end: historyLink(),
        blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` ${verb} ` }, { text: e.what, mono: true }, { text: `${facts ? ` (${facts})` : ''} ${e.action === 'delete' ? 'from' : 'to'} ${subject?.name ?? 'the record'}’s attachments.` }]], note: null }],
      };
    }

    case 'Link': {
      const from = ctx.records.get(textOf(changes, 'fromRecordId') ?? '') ?? null;
      const to = ctx.records.get(textOf(changes, 'toRecordId') ?? '') ?? null;
      const linkType = textOf(changes, 'linkTypeCode');
      const words = linkType ? label('LinkType', linkType).toLowerCase() : 'links to';
      const name = (r: typeof from, fallback: string): SayPart => (r ? { text: r.name, link: recordLink(r) } : { text: fallback });
      const verb = e.action === 'create' ? 'added a link on' : e.action === 'delete' ? 'removed a link from' : 'changed a link on';
      const note = textOf(changes, 'note');
      return {
        head: [saved],
        end: historyLink(),
        blocks: [
          {
            kind: 'say',
            lines: [
              [{ text: who, bold: true }, { text: ` ${verb} ` }, name(from, 'a record'), { text: ': ' }, { text: from?.name ?? 'A record' }, { text: ` ${words}`, bold: true }, { text: ' ' }, name(to, 'a record'), { text: '.' }, ...(ctx.mode === 'history' && e.action === 'create' ? [{ text: ' A link shows under Links on both records, so it is in both histories.' }] : [])],
            ],
            note,
          },
        ],
      };
    }

    case 'Review': {
      const note = textOf(changes, 'note');
      return { head: [at], end: historyLink(), blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` marked ${subject?.name ?? 'the record'} reviewed.` }]], note }] };
    }

    case 'ReminderAcknowledgement': {
      const quiet = textOf(changes, 'quietUntil');
      return {
        head: [at],
        end: historyLink(),
        blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` acknowledged a reminder on ${subject?.name ?? 'the record'}${quiet ? `: it stays quiet until ${formatDayOf(quiet)}` : ''}.` }]], note: textOf(changes, 'note') }],
      };
    }

    default:
      return { head: [at], end: historyLink(), blocks: [] };
  }
}

/** A system's or component's own event: created, changed, upgraded, archived, reviewed or exported. */
function recordDetail(
  save: AuditSave,
  e: AuditSaveEvent,
  changes: Json,
  ctx: SaveContext,
  label: LookupLabel,
  saved: string,
  at: string,
  who: string,
  history: DetailModel['end'],
): DetailModel {
  const subject = e.recordId ? (ctx.records.get(e.recordId) ?? null) : null;
  const name = subject?.name ?? e.what;
  const template = e.template;
  const own = ctx.mode === 'history' && e.recordId === ctx.recordId;
  const end: DetailModel['end'] = history ?? (!own && subject && ctx.mode === 'history' ? { text: `Open ${subject.name}`, link: recordLink(subject) } : null);

  if (e.action === 'archive' || e.action === 'restore') {
    const kind = e.entityType === 'System' ? 'system' : 'component';
    const words = e.action === 'archive' ? ' archived the ' : ' restored the ';
    const after = e.action === 'archive' ? (own ? ' It can be restored from its own page.' : ctx.mode === 'history' ? ` Its events stay in this history, and it can be restored from its own page.` : ' It can be restored from its own page.') : '';
    return { head: [at], end, blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: `${words}${kind} ` }, subject ? { text: subject.name, link: recordLink(subject) } : { text: name }, { text: `.${after}` }]], note: null }] };
  }

  if (e.action === 'review') {
    const due = textOf(changes, 'nextReviewDue');
    const review = save.events.find((x) => x.entityType === 'Review');
    return {
      head: [at],
      end,
      blocks: [{ kind: 'say', lines: [[{ text: who, bold: true }, { text: ` marked ${name} reviewed.${due ? ` The next review is due ${formatDayOf(due)}.` : ''}` }]], note: review ? textOf(review.changes as Json, 'note') : null }],
    };
  }

  if (e.action === 'export') {
    const onCall = changes['summary'] === 'on-call';
    const components = changes['includeComponents'] === true;
    const format = textOf(changes, 'format');
    const file = textOf(changes, 'fileName') ?? '';
    return {
      head: [at],
      end,
      blocks: [
        {
          kind: 'facts',
          facts: [
            { label: 'What', value: [{ text: onCall ? 'On-call summary' : 'The record' }], small: components || onCall ? `${name} and its components` : name },
            { label: 'Format', value: [{ text: (format ?? '').toUpperCase().replace('DOCX', 'Word').replace('MD', 'Markdown') }] },
            { label: 'File name', value: [{ text: file, mono: true }], copy: file, small: 'The file itself isn’t kept' },
          ],
        },
      ],
    };
  }

  const created = e.action === 'create';
  const upgrade = e.action === 'upgradeTemplate' && template?.fromVersion ? { from: template.fromVersion, to: template.version } : undefined;
  const document = asObject(changes['document']);
  const values = asObject(document?.['values']) ?? {};
  const rows: LedgerRow[] = [];
  if (upgrade && template) {
    rows.push({ kind: 'version', template: template.name, from: upgrade.from, to: upgrade.to });
  }

  for (const key of Object.keys(changes).filter((k) => !BOOKKEEPING.has(k) && k in RECORD_COLUMNS)) {
    if ((created && !['name', 'shortDescription', 'aliases', 'typeCode', 'classCode', 'ownerName', 'ownerEmail'].includes(key)) || (upgrade && key === 'templateVersion')) {
      continue;
    }

    const row = columnRow(key, asObject(changes[key]) ?? {}, label, ctx, created);
    if (row) {
      rows.push(row);
    }
  }

  for (const field of e.fields) {
    const row = fieldRow(field, asObject(values[field.key]) ?? {}, label, `${e.id}-${field.key}`, created, upgrade);
    if (row) {
      rows.push(row);
    }
  }

  const changed = rows.filter((r) => r.kind !== 'version').length;
  const head = [
    saved,
    created ? `Created with ${plural(changed, 'field')}` : upgrade ? 'Template upgrade' : changed >= 3 ? `${changed} fields in one save` : plural(changed, 'field'),
    ...(template ? [upgrade ? `Labels from ${template.name} v${upgrade.from} and v${upgrade.to}` : `Labels from ${template.name} v${template.version}`] : []),
  ];
  return {
    head,
    end,
    blocks: [
      {
        kind: 'ledger',
        created,
        caption: created ? `${name} as it was created` : upgrade ? 'What the template upgrade changed' : changed === 1 ? 'The field this save changed' : 'The fields this save changed, before and after',
        rows,
      },
    ],
  };
}

/** Sign-in activity and the clean-up, as a few facts. */
function signInFacts(e: AuditSaveEvent, changes: Json, ctx: SaveContext): Fact[] {
  const microsoft = changes['with'] === 'microsoft';
  const method: Fact = { label: 'Method', value: [{ text: microsoft ? 'Microsoft' : 'Password' }], method: microsoft ? 'microsoft' : 'password' };
  const account = e.entityType === 'User' ? ctx.accounts.get(e.entityId) : undefined;
  const accountFact: Fact[] =
    e.entityType === 'User'
      ? [{ label: 'Account', value: [{ text: account?.displayName ?? e.what }], link: account ? ['/admin/users', account.userName] : undefined, small: account ? [account.userName, account.role].filter(Boolean).join(' · ') : undefined }]
      : [];
  const ip = textOf(changes, 'ip');
  const agent = textOf(changes, 'userAgent');
  const where: Fact[] = [
    ...(ip ? [{ label: 'IP address', value: [{ text: ip, mono: true }], copy: ip }] : []),
    ...(agent ? [{ label: 'Browser', value: [{ text: browserName(agent) }], userAgent: agent, span: 2 as const }] : []),
  ];
  const until = textOf(changes, 'until');
  switch (e.action) {
    case 'signIn':
      return [
        method,
        ...accountFact,
        microsoft
          ? { label: 'Microsoft account', value: [{ text: textOf(changes, 'email') ?? 'Not given', mono: true }] }
          : { label: 'Outcome', value: [{ text: 'Signed in' }], small: changes['mode'] === 'sso' ? 'With a password while sign-in is SSO only' : undefined },
        ...where,
      ];
    case 'signOut':
      return [...accountFact, ...(ip ? [where[0]!] : []), { label: 'How', value: [{ text: 'Chose Sign out' }], small: 'Sessions that time out aren’t logged' }, ...where.filter((f) => f.label === 'Browser')];
    case 'wrongPassword': {
      if (typeof changes['typed'] === 'string') {
        return [
          { label: 'Name typed', value: [{ text: e.what.replace(/ \(.*$/, '') }], typed: true, small: `${e.what.replace(/^.*\(/, '').replace(')', '')}, no account has this user name` },
          method,
          { label: 'Outcome', value: [{ text: 'Refused' }], small: 'Wrong user name or password', bad: true },
          ...where,
        ];
      }

      const failures = typeof changes['failures'] === 'number' ? changes['failures'] : null;
      return [method, { label: 'Outcome', value: [{ text: 'Refused' }], small: changes['empty'] ? 'No password typed' : failures ? `Wrong password, the ${ordinal(failures)} in a row` : 'Wrong password', bad: true }, ...accountFact, ...where];
    }

    case 'lockout':
      return [
        method,
        changes['already']
          ? { label: 'Outcome', value: [{ text: 'Refused' }], small: `The account was locked out${until ? ` until ${localTime(until)}` : ''}`, bad: true }
          : { label: 'Outcome', value: [{ text: until ? `Locked until ${localTime(until)}` : 'Locked out' }], small: `15 minutes, after ${changes['failures'] ?? 5} wrong passwords in a row`, bad: true },
        ...accountFact,
        ...where,
      ];
    case 'signInRefused': {
      const objectId = textOf(changes, 'objectId');
      const linked = textOf(changes, 'linkedObjectId');
      const reason = REFUSALS[String(changes['reason'])] ?? 'refused';
      return [
        method,
        { label: 'Outcome', value: [{ text: 'Refused' }], small: reason[0]!.toUpperCase() + reason.slice(1), bad: true },
        ...accountFact,
        ...(microsoft && textOf(changes, 'email')
          ? [{ label: 'Microsoft account', value: [{ text: textOf(changes, 'email')!, mono: true }], small: objectId ? `Object ID ${objectId.slice(0, 8)}…${linked ? `, not the linked ${linked.slice(0, 8)}…` : ''}` : undefined }]
          : []),
        ...where,
      ];
    }

    default: {
      const removed = typeof changes['removed'] === 'number' ? changes['removed'] : 0;
      const days = typeof changes['days'] === 'number' ? changes['days'] : 365;
      return [
        { label: 'Removed', value: [{ text: plural(removed, 'sign-in event') }], small: 'Sign-ins, sign-outs, wrong passwords, lockouts and refusals' },
        { label: 'Cut-off', value: [{ text: `Before ${formatDayOf(localDayOfMoment(textOf(changes, 'before') ?? ''))}` }], small: `“Keep sign-in activity for” is ${plural(days, 'day')}` },
        { label: 'Ran on', value: [{ text: textOf(changes, 'server') ?? 'A server', mono: true }], small: 'One server a day, under the clean-up lease' },
        { label: 'Not touched', value: [{ text: 'Changes' }], small: 'Changes to records, templates, accounts, lookups and settings are kept forever', span: 3 },
      ];
    }
  }
}

function localDayOfMoment(moment: string): string {
  const d = new Date(moment);
  return Number.isNaN(d.getTime()) ? moment : `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/** The browser's name from its user agent (choice 5): "Edge 129 on Windows", "Safari 18 on iPhone". */
export function browserName(agent: string): string {
  const version = (pattern: RegExp) => agent.match(pattern)?.[1]?.split('.')[0];
  const browser =
    version(/Edg(?:e|A|iOS)?\/([\d.]+)/) ? `Edge ${version(/Edg(?:e|A|iOS)?\/([\d.]+)/)}`
    : version(/OPR\/([\d.]+)/) ? `Opera ${version(/OPR\/([\d.]+)/)}`
    : version(/Firefox\/([\d.]+)/) ? `Firefox ${version(/Firefox\/([\d.]+)/)}`
    : version(/FxiOS\/([\d.]+)/) ? `Firefox ${version(/FxiOS\/([\d.]+)/)}`
    : version(/CriOS\/([\d.]+)/) ? `Chrome ${version(/CriOS\/([\d.]+)/)}`
    : version(/Chrome\/([\d.]+)/) ? `Chrome ${version(/Chrome\/([\d.]+)/)}`
    : version(/Version\/([\d.]+).*Safari/) ? `Safari ${version(/Version\/([\d.]+).*Safari/)}`
    : null;
  const system =
    /iPhone/.test(agent) ? 'iPhone'
    : /iPad/.test(agent) ? 'iPad'
    : /Android/.test(agent) ? 'Android'
    : /Windows/.test(agent) ? 'Windows'
    : /Mac OS X|Macintosh/.test(agent) ? 'macOS'
    : /CrOS/.test(agent) ? 'ChromeOS'
    : /Linux/.test(agent) ? 'Linux'
    : null;
  return browser && system ? `${browser} on ${system}` : browser ?? (system ? `A browser on ${system}` : 'A browser or program');
}

/** An account and its roles. */
function usersDetail(save: AuditSave, ctx: SaveContext, saved: string): DetailModel {
  const e = save.events[0]!;
  const accountId = e.entityId.split('/')[0]!;
  const account = ctx.accounts.get(accountId);
  const name = account?.displayName ?? e.what;
  const end = account ? { text: `Open ${name}’s account`, link: ['/admin/users', account.userName] } : null;
  const rows: LedgerRow[] = [];
  const roles = save.events.filter((x) => x.entityType === 'UserRole');
  if (roles.length > 0) {
    const removed = roles.filter((x) => x.action === 'delete').map((x) => textOf(x.changes as Json, 'role')).filter((r): r is string => !!r);
    const added = roles.filter((x) => x.action === 'create').map((x) => textOf(x.changes as Json, 'role')).filter((r): r is string => !!r);
    const ladder = (role: string) => ['Reader', 'Editor', 'Administrator'].indexOf(role) + 1;
    const before = removed.length > 0 ? highest(removed) : null;
    const after = added.length > 0 ? highest(added) : null;
    rows.push({
      kind: 'short',
      path: 'Account',
      name: [{ text: 'Role' }],
      type: 'Roles nest: an Editor is also a Reader',
      old: before ? { text: before, ladder: ladder(before) } : e.action === 'create' ? 'None' : 'Unchanged',
      new: after ? { text: after, ladder: ladder(after) } : 'None',
    });
  }

  const account0 = save.events.find((x) => x.entityType === 'User');
  if (account0) {
    const changes = account0.changes as Json;
    for (const [key, word] of [['displayName', 'Name'], ['userName', 'User name'], ['email', 'Email'], ['isActive', 'Status'], ['lockoutEnd', 'Locked out until']] as const) {
      if (!(key in changes)) {
        continue;
      }

      const pair = pairOf(changes, key);
      const show = (v: unknown) =>
        key === 'isActive' ? (v ? 'Active' : 'Deactivated') : key === 'lockoutEnd' ? (typeof v === 'string' ? `${formatDayOf(localDayOfMoment(v))} ${localTime(v)}` : 'Not locked') : typeof v === 'string' ? v : '';
      rows.push({
        kind: 'short',
        path: 'Account',
        name: [{ text: word }],
        type: key === 'lockoutEnd' ? 'Date and time' : 'Text',
        old: pair.hasOld && (pair.old !== null || key === 'lockoutEnd') ? { text: show(pair.old) } : 'Empty',
        new: pair.hasNew && (pair.new !== null || key === 'lockoutEnd' || key === 'isActive') ? { text: show(pair.new) } : 'Empty',
      });
    }

    if (changes['password']) {
      rows.unshift({
        kind: 'sealed',
        path: 'Account',
        name: [{ text: 'Password' }],
        type: 'Stored only as a hash',
        chip: 'mod',
        chipText: account0.action === 'passwordReset' ? 'Reset' : account0.action === 'create' ? 'Set' : 'Changed',
        note: account0.action === 'passwordReset' ? `Shown once to ${whoOf(save, ctx).name}, then never again. The log records only that it changed.` : 'The log records only that it changed, never the password.',
      });
    }

    if (account0.action === 'link' || account0.action === 'unlink') {
      return {
        head: [`At ${localTime(save.at, true)}`],
        end,
        blocks: [{ kind: 'say', lines: [[{ text: name, bold: true }, { text: `’s account was ${account0.action === 'link' ? 'linked to' : 'unlinked from'} the Microsoft account ` }, { text: textOf(changes, 'email') ?? 'it had', mono: true }, { text: '.' }]], note: null }],
      };
    }
  }

  return {
    head: [saved, ...(roles.length > 0 && account0 ? ['The account and its roles in one save'] : [])],
    end,
    blocks: [{ kind: 'ledger', created: false, caption: 'What this save changed, before and after', rows }],
  };
}

function settingsDetail(save: AuditSave, saved: string): DetailModel {
  const page = settingsPage(save.events[0]!.entityId);
  const rows: LedgerRow[] = save.events.map((x) => {
    const changes = x.changes as Json;
    if (Object.values(changes).some((v) => asObject(v)?.['redacted'] === true)) {
      return { kind: 'sealed', path: SETTING_PATHS[x.entityId] ?? page.name, name: [{ text: x.what }], type: 'Stored encrypted', chip: 'mod', chipText: 'Changed', note: 'Recorded only as changed, never its value.' };
    }

    const pair = pairOf(changes, 'value');
    return {
      kind: 'short',
      path: SETTING_PATHS[x.entityId] ?? page.name,
      name: [{ text: x.what }],
      type: /Days$/.test(x.entityId) ? 'Days' : 'Setting',
      old: pair.hasOld && pair.old !== null ? { text: settingValue(x.entityId, pair.old) } : 'Not set',
      new: pair.hasNew && pair.new !== null ? { text: settingValue(x.entityId, pair.new) } : 'Not set',
    };
  });
  return { head: [saved], end: { text: `Open ${page.name}`, link: [page.link] }, blocks: [{ kind: 'ledger', created: false, caption: 'The setting before and after', rows }] };
}

const LOOKUP_PROPERTIES: Readonly<Record<string, string>> = {
  label: 'Label',
  isActive: 'Offered for new records',
  reviewCycleDays: 'Review cycle',
  inverseLabel: 'Inverse label',
  sortOrder: 'Order',
  code: 'Code',
};

function lookupsDetail(save: AuditSave, saved: string): DetailModel {
  const rows: LedgerRow[] = [];
  for (const x of save.events) {
    const changes = x.changes as Json;
    const code = textOf(changes, 'code') ?? '';
    const category = x.what.includes(': ') ? x.what.slice(0, x.what.indexOf(': ')) : x.what;
    for (const key of Object.keys(LOOKUP_PROPERTIES).filter((k) => k in changes && k !== 'code')) {
      const pair = pairOf(changes, key);
      const show = (v: unknown) => (key === 'isActive' ? (v ? 'Yes' : 'No') : key === 'reviewCycleDays' && typeof v === 'number' ? plural(v, 'day') : v === null || v === undefined ? '' : String(v));
      rows.push({
        kind: 'short',
        path: `${category} · ${code}`,
        name: [{ text: LOOKUP_PROPERTIES[key]! }],
        type: 'Text',
        old: pair.hasOld && pair.old !== null ? ledgerValue(show(pair.old), show(pair.new), 'text', (_, c) => c, 'old') : x.action === 'create' ? 'New value' : 'Empty',
        new: pair.hasNew && pair.new !== null ? ledgerValue(show(pair.new), show(pair.old), 'text', (_, c) => c, 'new') : x.action === 'delete' ? 'Removed' : 'Empty',
      });
    }
  }

  const first = save.events[0]!;
  const category = first.what.includes(': ') ? first.what.slice(0, first.what.indexOf(': ')) : first.what;
  return {
    head: [saved, ...(save.events.length === 1 && first.action === 'update' && !('code' in (first.changes as Json)) ? [`The code ${textOf(first.changes as Json, 'code') ?? ''} is unchanged, so records keep it`.replace('  ', ' ')] : [])],
    end: { text: `Open ${category}`, link: ['/admin/lookups'] },
    blocks: [{ kind: 'ledger', created: false, caption: 'The values before and after', rows }],
  };
}

function templatesDetail(save: AuditSave, saved: string): DetailModel {
  const e = save.events[0]!;
  const id = e.entityId.split('/')[0]!;
  const name = e.what.replace(/ v\d+$/, '');
  const published = save.events.find((x) => x.entityType === 'Template' && x.action === 'publish');
  const end = { text: `Open ${name}`, link: ['/admin/templates', id] };
  if (published) {
    const pair = pairOf(published.changes as Json, 'currentVersion');
    const from = typeof pair.old === 'number' ? pair.old : 0;
    const to = typeof pair.new === 'number' ? pair.new : from + 1;
    return {
      head: [saved, 'The template and its draft in one save'],
      end,
      blocks: [
        { kind: 'ledger', created: false, caption: 'What publishing changed', rows: [{ kind: 'version', template: name, from, to }] },
        { kind: 'help', text: `Records on an older version move to v${to} from their own pages.` },
      ],
    };
  }

  const changes = e.changes as Json;
  const rows: LedgerRow[] = ['name', 'description']
    .filter((key) => key in changes)
    .map((key) => {
      const pair = pairOf(changes, key);
      return {
        kind: 'short' as const,
        path: 'Template',
        name: [{ text: key === 'name' ? 'Name' : 'Description' }],
        type: 'Text',
        old: pair.hasOld && pair.old ? ledgerValue(pair.old, pair.new, 'text', (_, c) => c, 'old') : 'Empty',
        new: pair.hasNew && pair.new ? ledgerValue(pair.new, pair.old, 'text', (_, c) => c, 'new') : 'Empty',
      };
    });
  return rows.length > 0
    ? { head: [saved], end, blocks: [{ kind: 'ledger', created: e.action === 'create', caption: 'The template before and after', rows }] }
    : { head: [`At ${localTime(save.at, true)}`], end, blocks: [] };
}

~~~~

Create `client/src/app/audit/save-view.ts`:

~~~~ts
import type { AuditAccountRef, AuditRecordRef, AuditSave, AuditSaveEvent } from '../api/types';

/**
 * One save as both logs list it (the audit history spec, 3.1 and 3.2; the samples' shape): its time, the lamp on the
 * spine, what happened in a sentence, what it was about, and who. Worked out from the save's events and the records and
 * accounts the page of saves names. Both logs show names, never "you" (choice 14).
 */

/** The lamp on the spine: what kind of thing happened. */
export type Mark = 'create' | 'update' | 'reveal' | 'review' | 'archive' | 'export' | 'in' | 'out' | 'fail' | 'prune';

/** A run of words; names of things that are codes (a file, a secret, a host) are in the mono face. */
export interface Part {
  readonly text: string;
  readonly mono?: boolean;
}

/** What a save was about, under its sentence: a kind or an area, a name (a link while it exists), a few words. */
export interface MetaPart {
  readonly kind: 'tag' | 'area' | 'text' | 'link' | 'sep' | 'archived' | 'typed';
  readonly text: string;
  readonly link?: readonly string[];
}

/** Who made a save: a person, VITALS on its own, or nobody (a user name no account has). */
export interface Who {
  readonly kind: 'person' | 'vitals' | 'nobody';
  readonly initials: string;
  readonly name: string;
  readonly sub: string | null;
}

/** What a page of saves knows: whose history it is (none for the Audit log), and the records and accounts it names. */
export interface SaveContext {
  readonly mode: 'history' | 'log';
  readonly recordId: string | null;
  readonly records: ReadonlyMap<string, AuditRecordRef>;
  readonly accounts: ReadonlyMap<string, AuditAccountRef>;
}

export interface SaveView {
  /** Unique on the page: the moment and the author. */
  readonly key: string;
  readonly at: string;
  /** The local day ("2026-10-10") and time ("14:07"). */
  readonly day: string;
  readonly time: string;
  readonly mark: Mark;
  readonly summary: readonly Part[];
  readonly meta: readonly MetaPart[];
  readonly who: Who;
  readonly save: AuditSave;
}

export const SIGN_IN_ACTIONS: readonly string[] = ['signIn', 'signOut', 'wrongPassword', 'lockout', 'signInRefused'];

/** A context from a page of saves. */
export function contextOf(page: { readonly records: readonly AuditRecordRef[]; readonly accounts: readonly AuditAccountRef[] }, recordId: string | null): SaveContext {
  return {
    mode: recordId ? 'history' : 'log',
    recordId,
    records: new Map(page.records.map((r) => [r.id, r])),
    accounts: new Map(page.accounts.map((a) => [a.id, a])),
  };
}

/** A recorded value: a pair's new value (its old one, for something removed), or the value itself. */
export function valueOf(changes: Readonly<Record<string, unknown>>, key: string): unknown {
  const value = changes[key];
  if (value !== null && typeof value === 'object' && !Array.isArray(value) && ('new' in value || 'old' in value)) {
    const pair = value as { new?: unknown; old?: unknown };
    return pair.new ?? pair.old;
  }

  return value;
}

/** A recorded value as text, or null. */
export function textOf(changes: Readonly<Record<string, unknown>>, key: string): string | null {
  const value = valueOf(changes, key);
  return typeof value === 'string' && value.length > 0 ? value : typeof value === 'number' ? String(value) : null;
}

/** "Long description and Servers"; "Long description, Servers and 4 more" past three. */
export function listed(names: readonly string[], noun = 'more'): string {
  if (names.length <= 1) {
    return names[0] ?? '';
  }

  if (names.length <= 3) {
    return `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
  }

  return `${names.slice(0, 2).join(', ')} and ${names.length - 2} ${noun}`;
}

/** "the 4th". */
export function ordinal(n: number): string {
  const tens = n % 100;
  const suffix = tens >= 11 && tens <= 13 ? 'th' : n % 10 === 1 ? 'st' : n % 10 === 2 ? 'nd' : n % 10 === 3 ? 'rd' : 'th';
  return `${n}${suffix}`;
}

export function plural(n: number, one: string, many = `${one}s`): string {
  return `${n.toLocaleString('en-US')} ${n === 1 ? one : many}`;
}

/** Up to two initials of a name: "Dana Whitfield" → "DW". */
export function initials(name: string): string {
  const words = name.split(/\s+/).filter((w) => /[\p{L}\p{N}]/u.test(w));
  return ((words[0]?.[0] ?? '?') + (words.length > 1 ? (words.at(-1)?.[0] ?? '') : '')).toUpperCase();
}

const pad = (n: number) => String(n).padStart(2, '0');

/** The local day of a moment: "2026-10-10". */
export function localDay(moment: string | Date): string {
  const d = typeof moment === 'string' ? new Date(moment) : moment;
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

/** The local time of a moment, 24-hour: "14:07", or with seconds "14:07:22". */
export function localTime(moment: string, seconds = false): string {
  const d = new Date(moment);
  return `${pad(d.getHours())}:${pad(d.getMinutes())}${seconds ? `:${pad(d.getSeconds())}` : ''}`;
}

/** The record's page: a system's or a component's. */
export function recordLink(record: AuditRecordRef, history = false): readonly string[] {
  return [record.kind === 'system' ? '/systems' : '/components', record.id, ...(history ? ['history'] : [])];
}

/** Each event's record, as the page names it. */
function recordOf(ctx: SaveContext, id: string | null | undefined): AuditRecordRef | null {
  return id ? (ctx.records.get(id) ?? null) : null;
}

/** "Rich text", "List of servers": what a field holds, in a word or two. */
const TYPE_WORDS: Readonly<Record<string, string>> = {
  text: 'Text',
  richText: 'Rich text',
  number: 'Number',
  date: 'Date',
  checkbox: 'Yes or no',
  url: 'Web address',
  hostName: 'Host name',
  ipAddress: 'IP address',
  recordLink: 'Link to a record',
  externalReference: 'Reference',
  attachment: 'File',
  secret: 'Secret',
  certificate: 'Certificate',
  contact: 'Contact',
  server: 'Server',
  table: 'Table',
};

const ITEM_WORDS: Readonly<Record<string, string>> = {
  server: 'servers',
  contact: 'contacts',
  secret: 'secrets',
  certificate: 'certificates',
  hostName: 'host names',
  ipAddress: 'IP addresses',
  text: 'entries',
  url: 'addresses',
  attachment: 'files',
  recordLink: 'links',
};

export function typeWords(type: string, settings?: Readonly<Record<string, unknown>> | null): string {
  if (type === 'list') {
    const item = typeof settings?.['itemType'] === 'string' ? (settings['itemType'] as string) : '';
    return `List of ${ITEM_WORDS[item] ?? 'items'}`;
  }

  return TYPE_WORDS[type] ?? 'Value';
}

/** What a system's or component's own columns are called on its page. */
export const RECORD_COLUMNS: Readonly<Record<string, string>> = {
  name: 'Name',
  shortDescription: 'Description',
  aliases: 'Also known as',
  typeCode: 'Type',
  classCode: 'Class',
  ownerName: 'Owner',
  ownerEmail: 'Owner’s email',
  parentComponentId: 'Part of',
  sortOrder: 'Position',
  nextReviewDue: 'Next review due',
  lastReviewedAt: 'Last reviewed',
};

/** Why a sign-in was refused, after "refused:". */
export const REFUSALS: Readonly<Record<string, string>> = {
  noAccount: 'no account has this email',
  deactivated: 'the account is deactivated',
  linkedElsewhere: 'linked to a different Microsoft account',
  notInGroup: 'not in an allowed group',
  tooManyGroups: 'in too many groups to check',
  otherTenant: 'an account from another organization',
  passwordsOff: 'only Administrators keep a password while sign-in is SSO only',
};

const EXPORT_FORMATS: Readonly<Record<string, string>> = { pdf: 'a PDF', docx: 'a Word document', word: 'a Word document', md: 'Markdown', markdown: 'Markdown', html: 'a web page', json: 'JSON' };

export function exportFormat(format: string | null): string {
  return (format && EXPORT_FORMATS[format.toLowerCase()]) ?? format ?? 'a file';
}

/** The record's own field labels and section, from the event (the server reads them from the template version in force). */
export function fieldNames(event: AuditSaveEvent): string[] {
  const changes = event.changes as Readonly<Record<string, unknown>>;
  const columns = Object.keys(changes).filter((key) => key in RECORD_COLUMNS && key !== 'sortOrder' && key !== 'lastReviewedAt' && key !== 'nextReviewDue').map((key) => RECORD_COLUMNS[key]!);
  return [...columns, ...event.fields.map((f) => f.label)];
}

/** Who made a save. */
export function whoOf(save: AuditSave, ctx: SaveContext): Who {
  const first = save.events[0];
  if (!save.userId) {
    if (first?.entityType === 'SignIn') {
      return { kind: 'nobody', initials: '?', name: 'No account', sub: null };
    }

    return { kind: 'vitals', initials: 'V', name: 'VITALS', sub: first?.action === 'prune' ? 'daily clean-up' : null };
  }

  const account = ctx.accounts.get(save.userId);
  const name = account?.displayName ?? save.userName;
  return { kind: 'person', initials: initials(name), name, sub: account?.userName ?? null };
}

/** The lamp for a save. */
export function markOf(save: AuditSave): Mark {
  const e = save.events[0]!;
  switch (e.action) {
    case 'signIn':
      return 'in';
    case 'signOut':
      return 'out';
    case 'wrongPassword':
    case 'lockout':
    case 'signInRefused':
      return 'fail';
    case 'prune':
      return 'prune';
    case 'reveal':
      return 'reveal';
    case 'review':
      return 'review';
    case 'archive':
      return 'archive';
    case 'export':
      return 'export';
    case 'create':
      return 'create';
    case 'publish':
      return 'create';
    default:
      return e.entityType === 'LookupValue' && save.events.every((x) => x.action === 'create') ? 'create' : 'update';
  }
}

/** A save, as both logs list it. */
export function viewOf(save: AuditSave, ctx: SaveContext): SaveView {
  const { summary, meta } = describe(save, ctx);
  return {
    key: `${save.at}|${save.userId ?? ''}|${save.userName}`,
    at: save.at,
    day: localDay(save.at),
    time: localTime(save.at),
    mark: markOf(save),
    summary,
    meta,
    who: whoOf(save, ctx),
    save,
  };
}

function describe(save: AuditSave, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const e = save.events[0]!;
  const changes = e.changes as Readonly<Record<string, unknown>>;
  if (SIGN_IN_ACTIONS.includes(e.action) || e.action === 'prune') {
    return signIn(e, changes, ctx);
  }

  if (e.entityType === 'AuditLog') {
    return { summary: [{ text: 'Downloaded the audit log as CSV' }], meta: [{ kind: 'area', text: 'Exports' }, { kind: 'text', text: 'Audit log' }] };
  }

  if (e.entityType === 'BulkExport') {
    const format = textOf(changes, 'format');
    return {
      summary: [{ text: e.action === 'export' ? `Downloaded the bulk export of every system${format ? ` as ${exportFormat(format)}` : ''}` : `Asked for a bulk export of every system${format ? ` as ${exportFormat(format)}` : ''}` }],
      meta: [{ kind: 'area', text: 'Exports' }, { kind: 'text', text: 'Every system' }],
    };
  }

  switch (e.area) {
    case 'users':
      return users(save, e, changes, ctx);
    case 'settings':
      return settings(save);
    case 'lookups':
      return lookups(save, e);
    case 'templates':
      return templates(save, e, changes);
    default:
      return record(save, e, changes, ctx);
  }
}

/** Sign-in activity and the clean-up. */
function signIn(e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const area: MetaPart = { kind: 'area', text: 'Sign-in' };
  const account = e.entityType === 'User' ? ctx.accounts.get(e.entityId) : undefined;
  const who: MetaPart[] = account
    ? [{ kind: 'link', text: account.displayName, link: ['/admin/users', account.userName] }]
    : e.entityType === 'User'
      ? [{ kind: 'text', text: e.what }]
      : [];
  const microsoft = changes['with'] === 'microsoft';
  switch (e.action) {
    case 'signIn':
      return {
        summary: [{ text: microsoft ? 'Signed in with Microsoft' : changes['mode'] === 'sso' ? 'Signed in with a password while sign-in is SSO only' : 'Signed in with a password' }],
        meta: [area, ...who],
      };
    case 'signOut':
      return { summary: [{ text: 'Signed out' }], meta: [area, ...who] };
    case 'wrongPassword': {
      if (typeof changes['typed'] === 'string') {
        return { summary: [{ text: 'Wrong password for an unknown user name' }], meta: [area, { kind: 'text', text: 'Typed' }, { kind: 'typed', text: e.what.replace(/ \(.*$/, '') }] };
      }

      const failures = typeof changes['failures'] === 'number' ? changes['failures'] : null;
      return {
        summary: [{ text: changes['empty'] ? 'Sign-in without a password' : 'Wrong password' }],
        meta: [area, ...who, ...(failures && failures > 1 ? [{ kind: 'text' as const, text: `the ${ordinal(failures)} in a row` }] : [])],
      };
    }

    case 'lockout':
      return {
        summary: [{ text: changes['already'] ? 'Tried to sign in while locked out' : `Locked out after ${changes['failures'] ?? 5} wrong passwords` }],
        meta: [area, ...who],
      };
    case 'signInRefused': {
      const reason = REFUSALS[String(changes['reason'])] ?? 'refused';
      const email = typeof changes['email'] === 'string' ? changes['email'] : null;
      return {
        summary: [{ text: `${microsoft ? 'Microsoft' : 'Password'} sign-in refused: ${reason}` }],
        meta: [area, ...(who.length > 0 ? who : email ? [{ kind: 'text' as const, text: email }] : [{ kind: 'text' as const, text: 'No account' }])],
      };
    }

    default: {
      const removed = typeof changes['removed'] === 'number' ? changes['removed'] : 0;
      const days = typeof changes['days'] === 'number' ? changes['days'] : null;
      return {
        summary: [{ text: `Removed ${plural(removed, 'sign-in event')}${days ? ` older than ${plural(days, 'day')}` : ''}` }],
        meta: [area, { kind: 'text', text: 'Daily clean-up' }],
      };
    }
  }
}

/** An account and its roles. */
function users(save: AuditSave, e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const accountId = e.entityId.split('/')[0]!;
  const account = ctx.accounts.get(accountId);
  const name = account?.displayName ?? e.what;
  const meta: MetaPart[] = [{ kind: 'area', text: 'Users and roles' }, account ? { kind: 'link', text: name, link: ['/admin/users', account.userName] } : { kind: 'text', text: name }];
  const roles = save.events.filter((x) => x.entityType === 'UserRole');
  const added = roles.filter((x) => x.action === 'create').map((x) => textOf(x.changes as Record<string, unknown>, 'role')).filter((r): r is string => !!r);
  let text: string;
  if (e.action === 'create' && e.entityType === 'User') {
    text = `Created ${name}’s account`;
  } else if (e.action === 'passwordReset') {
    text = `Reset ${name}’s password`;
  } else if (e.action === 'link') {
    text = `Linked ${name}’s account to Microsoft`;
  } else if (e.action === 'unlink') {
    text = `Unlinked ${name}’s account from Microsoft`;
  } else if (e.entityType === 'User' && changes['isActive'] && typeof changes['isActive'] === 'object') {
    text = (changes['isActive'] as { new?: unknown }).new ? `Reactivated ${name}’s account` : `Deactivated ${name}’s account`;
  } else if (added.length > 0) {
    text = `Changed ${name}’s role to ${highest(added)}`;
  } else if (roles.length > 0) {
    text = `Changed ${name}’s roles`;
  } else if (changes['password']) {
    text = `Changed ${name}’s password`;
  } else {
    text = `Changed ${name}’s account`;
  }

  return { summary: [{ text }], meta };
}

const ROLES = ['Reader', 'Editor', 'Administrator'];

export function highest(roles: readonly string[]): string {
  return [...roles].sort((a, b) => ROLES.indexOf(b) - ROLES.indexOf(a))[0] ?? 'no role';
}

/** Settings pages: the general Settings, the export theme, reminders, sign-in. */
export function settingsPage(key: string): { readonly name: string; readonly link: string } {
  if (key.startsWith('ExportTheme')) {
    return { name: 'Export theme', link: '/admin/export-theme' };
  }

  if (key.startsWith('Reminders')) {
    return { name: 'Reminder settings', link: '/admin/reminders' };
  }

  if (key.startsWith('SignIn') && key !== 'SignInRetentionDays') {
    return { name: 'Sign-in', link: '/admin/sign-in' };
  }

  return { name: 'Settings', link: '/admin/settings' };
}

function settings(save: AuditSave): { summary: Part[]; meta: MetaPart[] } {
  const names = [...new Set(save.events.map((x) => x.what))];
  const page = settingsPage(save.events[0]!.entityId);
  return { summary: [{ text: `Changed ${listed(names)}` }], meta: [{ kind: 'area', text: 'Settings' }, { kind: 'link', text: page.name, link: [page.link] }] };
}

/** Lookup lists by their category: the name and the Lookups page's slug. */
export const LOOKUP_LISTS: Readonly<Record<string, { readonly name: string; readonly slug: string }>> = {
  SystemType: { name: 'System types', slug: 'system-types' },
  SystemClass: { name: 'System classes', slug: 'system-classes' },
  Environment: { name: 'Environments', slug: 'environments' },
  LinkType: { name: 'Link types', slug: 'link-types' },
};

function lookups(save: AuditSave, e: AuditSaveEvent): { summary: Part[]; meta: MetaPart[] } {
  const [category, label] = e.what.includes(': ') ? [e.what.slice(0, e.what.indexOf(': ')), e.what.slice(e.what.indexOf(': ') + 2)] : [e.what, ''];
  const list = Object.values(LOOKUP_LISTS).find((l) => l.name === category);
  const code = textOf(e.changes as Record<string, unknown>, 'code');
  const meta: MetaPart[] = [{ kind: 'area', text: 'Lookups' }, list ? { kind: 'link', text: list.name, link: ['/admin/lookups', list.slug] } : { kind: 'text', text: category }];
  if (save.events.length > 1) {
    return { summary: [{ text: `Changed ${plural(save.events.length, 'value')} in ${category}` }], meta };
  }

  const changes = e.changes as Readonly<Record<string, unknown>>;
  const text =
    e.action === 'create' ? `Added ${label} to ${category}`
    : e.action === 'delete' ? `Removed ${label} from ${category}`
    : Object.keys(changes).filter((key) => key !== 'code').join() === 'label' ? `Renamed a value in ${category}`
    : `Changed ${label} in ${category}`;
  return { summary: [{ text }], meta: [...meta, ...(code ? [{ kind: 'text' as const, text: code }] : [])] };
}

function templates(save: AuditSave, e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>): { summary: Part[]; meta: MetaPart[] } {
  const name = e.what.replace(/ v\d+$/, '');
  const id = e.entityId.split('/')[0]!;
  const meta: MetaPart[] = [{ kind: 'area', text: 'Templates' }, { kind: 'link', text: name, link: ['/admin/templates', id] }];
  const published = save.events.find((x) => x.entityType === 'Template' && x.action === 'publish');
  if (published) {
    const version = (published.changes as Record<string, { new?: unknown }>)['currentVersion']?.new;
    return { summary: [{ text: `Published ${name}${typeof version === 'number' ? ` v${version}` : ''}` }], meta };
  }

  const text =
    e.entityType === 'TemplateDraft' ? `Discarded the draft of ${name}`
    : e.action === 'create' ? `Created the template ${name}`
    : e.action === 'archive' ? `Archived the template ${name}`
    : e.action === 'restore' ? `Restored the template ${name}`
    : 'name' in changes ? `Renamed the template ${name}`
    : `Changed the template ${name}`;
  return { summary: [{ text }], meta };
}

/** A system, a component, or what hangs off one. */
function record(save: AuditSave, e: AuditSaveEvent, changes: Readonly<Record<string, unknown>>, ctx: SaveContext): { summary: Part[]; meta: MetaPart[] } {
  const subject = recordOf(ctx, e.recordId);
  const own = ctx.mode === 'history' && e.recordId === ctx.recordId;
  const name = subject?.name ?? e.what;
  // Where the record is said: its name in its own history, a link anywhere else; in the Audit log, after the area.
  const place: MetaPart[] =
    ctx.mode === 'log'
      ? [{ kind: 'area', text: 'Records' }, subject ? { kind: 'link', text: subject.name, link: recordLink(subject, true) } : { kind: 'text', text: name }]
      : [];
  const kindTag = (text: string): MetaPart[] => (ctx.mode === 'history' ? [{ kind: 'tag', text }] : []);
  const on = (): MetaPart[] => {
    if (ctx.mode === 'log' || own || !subject) {
      return [];
    }

    return [{ kind: 'text', text: 'on' }, { kind: 'link', text: subject.name, link: recordLink(subject) }];
  };

  switch (e.entityType) {
    case 'System':
    case 'Component': {
      const kind = e.entityType === 'System' ? 'System' : 'Component';
      const nameMeta: MetaPart[] =
        ctx.mode === 'log' ? place
        : own ? (subject?.kind === 'component' && subject.systemName ? [{ kind: 'text', text: `of ${subject.systemName}` }] : [{ kind: 'text', text: name }])
        : subject ? [{ kind: 'link', text: subject.name, link: recordLink(subject) }]
        : [{ kind: 'text', text: name }];
      const tags = (...more: MetaPart[]): MetaPart[] => [...kindTag(kind), ...nameMeta, ...more];
      const template = e.template;
      switch (e.action) {
        case 'create':
          return { summary: [{ text: `Created ${name}` }], meta: tags(...(template ? [sep(), { kind: 'text' as const, text: `${template.name} v${template.version}` }] : [])) };
        case 'upgradeTemplate':
          return {
            summary: [{ text: `Upgraded the template to ${template?.name ?? 'its newest version'}${template ? ` v${template.version}` : ''}` }],
            meta: tags(...(template?.fromVersion ? [sep(), { kind: 'text' as const, text: `from v${template.fromVersion}` }] : [])),
          };
        case 'archive':
          return { summary: [{ text: `Archived ${name}` }], meta: tags(...(subject?.isArchived ? [{ kind: 'archived' as const, text: 'Archived' }] : [])) };
        case 'restore':
          return { summary: [{ text: `Restored ${name}` }], meta: tags() };
        case 'review': {
          const due = textOf(changes, 'nextReviewDue');
          return { summary: [{ text: `Marked ${name} reviewed` }], meta: [...(ctx.mode === 'history' ? [{ kind: 'tag' as const, text: 'Review' }] : place), ...(due ? [{ kind: 'text' as const, text: `next due ${formatDayOf(due)}` }] : [])] };
        }

        case 'export': {
          const onCall = changes['summary'] === 'on-call';
          const format = exportFormat(textOf(changes, 'format'));
          return {
            summary: [{ text: onCall ? `Exported ${ctx.mode === 'log' ? `${name}’s` : 'the'} on-call summary as ${format}` : `Exported ${name} as ${format}` }],
            meta: ctx.mode === 'log' ? [{ kind: 'area', text: 'Exports' }, ...(subject ? [{ kind: 'link' as const, text: subject.name, link: recordLink(subject, true) }] : [{ kind: 'text' as const, text: name }])] : [{ kind: 'tag', text: 'Export' }, ...nameMeta],
          };
        }

        default: {
          const names = fieldNames(e);
          const moved = names.length === 0 && ('parentComponentId' in changes || 'sortOrder' in changes);
          const count = names.length;
          return {
            summary: [{ text: moved ? `Moved ${name}` : count === 0 ? `Changed ${name}` : `Changed ${listed(names)}` }],
            meta: tags(...(count > 0 ? [sep(), { kind: 'text' as const, text: plural(count, 'field') }] : [])),
          };
        }
      }
    }

    case 'KnowledgeEntry': {
      const verb = e.action === 'create' ? 'Added' : e.action === 'delete' ? 'Deleted' : 'Changed';
      return { summary: [{ text: `${verb} ${e.what}` }], meta: [...kindTag('Knowledge entry'), ...on(), ...place, ...(ctx.mode === 'log' ? [{ kind: 'text' as const, text: 'Knowledge entry' }] : [])] };
    }

    case 'Attachment': {
      const verb = e.action === 'create' ? 'Added' : e.action === 'delete' ? 'Deleted' : 'Changed';
      const where: MetaPart[] = ctx.mode === 'history' ? (own ? [{ kind: 'text', text: 'Attachments' }] : on()) : [...place, { kind: 'text', text: 'Attachment' }];
      return { summary: [{ text: `${verb} ` }, { text: e.what, mono: true }], meta: [...kindTag('Attachment'), ...where] };
    }

    case 'Link': {
      const from = recordOf(ctx, textOf(changes, 'fromRecordId'));
      const to = recordOf(ctx, textOf(changes, 'toRecordId'));
      const fromName = from?.name ?? 'a record';
      const toName = to?.name ?? 'a record';
      const verb = e.action === 'create' ? `Linked ${fromName} to ${toName}` : e.action === 'delete' ? `Removed the link from ${fromName} to ${toName}` : `Changed the link from ${fromName} to ${toName}`;
      const ends: MetaPart[] = [];
      if (ctx.mode === 'history') {
        if (to && to.id === ctx.recordId) {
          ends.push({ kind: 'text', text: `to ${to.name}, from` }, ...(from ? [{ kind: 'link' as const, text: from.name, link: recordLink(from) }] : [{ kind: 'text' as const, text: fromName }]));
        } else {
          ends.push({ kind: 'text', text: 'from' }, ...(from ? (from.id === ctx.recordId ? [{ kind: 'text' as const, text: from.name }] : [{ kind: 'link' as const, text: from.name, link: recordLink(from) }]) : [{ kind: 'text' as const, text: fromName }]));
        }
      }

      return { summary: [{ text: verb }], meta: [...kindTag('Link'), ...ends, ...place, ...(ctx.mode === 'log' ? [{ kind: 'text' as const, text: 'Link' }] : [])] };
    }

    case 'Review':
      return { summary: [{ text: `Marked ${name} reviewed` }], meta: [...kindTag('Review'), ...on(), ...place] };
    case 'SecretValue': {
      const verb = e.action === 'reveal' ? 'Viewed' : e.action === 'create' ? 'Set' : e.action === 'delete' ? 'Cleared' : 'Replaced';
      const field = e.fields[0];
      const path = field ? [field.section, field.label].filter(Boolean).join(' › ') : '';
      return {
        summary: [{ text: `${verb} the value of ` }, { text: e.what, mono: !/\s/.test(e.what) }],
        meta: ctx.mode === 'history' ? [{ kind: 'tag', text: 'Secret' }, ...(path ? [{ kind: 'text' as const, text: path }] : []), ...on()] : [...place, { kind: 'text', text: 'Secret' }],
      };
    }

    case 'ReminderAcknowledgement':
      return { summary: [{ text: `Acknowledged a reminder on ${name}` }], meta: [...kindTag('Reminder'), ...on(), ...place] };
    default:
      return { summary: [{ text: `Changed ${e.what}` }], meta: place };
  }
}

function sep(): MetaPart {
  return { kind: 'sep', text: '·' };
}

const dayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' });

/** A calendar day ("2027-01-06") as "Jan 6, 2027". */
export function formatDayOf(day: string): string {
  const [y, m, d] = day.slice(0, 10).split('-').map(Number);
  return y && m && d ? dayFormat.format(new Date(Date.UTC(y, m - 1, d))) : day;
}
~~~~

Create `client/src/app/audit/word-diff.ts`:

~~~~ts
/**
 * Words added and removed between two texts (the audit history spec, 3.1 and choice 3), worked out in the browser from
 * the old and new values the audit log holds. A small Myers diff over words: a word keeps its inner hyphens, dots,
 * colons and slashes ("three-year", "10.20.4.12", "01:30"), so a changed time or address reads as one change. Spaces
 * between two changes join them, so "annual subscription" → "three-year plan" is one removal and one addition.
 */

/** A run of the text: the same in both, added in the new one, or removed from the old one. */
export interface Piece {
  readonly kind: 'same' | 'add' | 'del';
  readonly text: string;
}

const WORDS = /[\p{L}\p{N}](?:[\p{L}\p{N}_'’.:/@-]*[\p{L}\p{N}])?|\s+|[^\s\p{L}\p{N}]/gu;

/** A text as its words, spaces and marks. */
export function tokens(text: string): string[] {
  return text.match(WORDS) ?? [];
}

/** The shortest edit from `a` to `b` (Myers), as runs of equal, added and removed tokens. */
export function diff<T>(a: readonly T[], b: readonly T[], same: (x: T, y: T) => boolean = (x, y) => x === y): { kind: Piece['kind']; items: T[] }[] {
  // The common start and end need no search.
  let start = 0;
  while (start < a.length && start < b.length && same(a[start]!, b[start]!)) {
    start++;
  }

  let endA = a.length;
  let endB = b.length;
  while (endA > start && endB > start && same(a[endA - 1]!, b[endB - 1]!)) {
    endA--;
    endB--;
  }

  const n = endA - start;
  const m = endB - start;
  const max = n + m;
  const offset = max + 1;
  const v = new Array<number>(2 * max + 3).fill(0);
  const trace: number[][] = [];
  let found = n === 0 && m === 0;
  for (let d = 0; d <= max && !found; d++) {
    trace.push(v.slice());
    for (let k = -d; k <= d; k += 2) {
      let x = k === -d || (k !== d && v[offset + k - 1]! < v[offset + k + 1]!) ? v[offset + k + 1]! : v[offset + k - 1]! + 1;
      let y = x - k;
      while (x < n && y < m && same(a[start + x]!, b[start + y]!)) {
        x++;
        y++;
      }

      v[offset + k] = x;
      if (x >= n && y >= m) {
        found = true;
        break;
      }
    }
  }

  // Back from the end: each step of the trace is one insertion or deletion, after a run of equal tokens.
  const steps: { kind: Piece['kind']; item: T }[] = [];
  let x = n;
  let y = m;
  for (let d = trace.length - 1; d >= 0 && (x > 0 || y > 0); d--) {
    const before = trace[d]!;
    const k = x - y;
    const down = k === -d || (k !== d && before[offset + k - 1]! < before[offset + k + 1]!);
    const prevK = down ? k + 1 : k - 1;
    const prevX = before[offset + prevK]!;
    const prevY = prevX - prevK;
    while (x > prevX && y > prevY) {
      steps.push({ kind: 'same', item: a[start + x - 1]! });
      x--;
      y--;
    }

    if (d > 0) {
      if (down) {
        steps.push({ kind: 'add', item: b[start + y - 1]! });
        y--;
      } else {
        steps.push({ kind: 'del', item: a[start + x - 1]! });
        x--;
      }
    }
  }

  while (x > 0 && y > 0) {
    steps.push({ kind: 'same', item: a[start + x - 1]! });
    x--;
    y--;
  }

  steps.reverse();
  const all = [...a.slice(0, start).map((item) => ({ kind: 'same' as const, item })), ...steps, ...a.slice(endA).map((item) => ({ kind: 'same' as const, item }))];
  const runs: { kind: Piece['kind']; items: T[] }[] = [];
  for (const step of all) {
    const last = runs.at(-1);
    if (last && last.kind === step.kind) {
      last.items.push(step.item);
    } else {
      runs.push({ kind: step.kind, items: [step.item] });
    }
  }

  return slide(runs, same);
}

/**
 * Moves each addition or removal that sits between equal runs as far right as it can go and stay the same edit, so it
 * starts after what it follows and ends where its own text ends: a new paragraph is "</p><p>…" after the old one's end,
 * not a stray full stop in the old paragraph and most of the new one.
 */
function slide<T>(runs: { kind: Piece['kind']; items: T[] }[], same: (x: T, y: T) => boolean): { kind: Piece['kind']; items: T[] }[] {
  for (let i = 1; i < runs.length - 1; i++) {
    const before = runs[i - 1]!;
    const run = runs[i]!;
    const after = runs[i + 1]!;
    if (run.kind === 'same' || before.kind !== 'same' || after.kind !== 'same') {
      continue;
    }

    while (after.items.length > 0 && same(run.items[0]!, after.items[0]!)) {
      before.items.push(run.items.shift()!);
      run.items.push(after.items.shift()!);
    }
  }

  return runs.filter((run) => run.items.length > 0).reduce<{ kind: Piece['kind']; items: T[] }[]>((merged, run) => {
    const last = merged.at(-1);
    if (last && last.kind === run.kind) {
      last.items.push(...run.items);
    } else {
      merged.push(run);
    }

    return merged;
  }, []);
}

/** The words of `before` and `after`, each run marked same, added or removed, with removals before additions. */
export function diffWords(before: string, after: string): Piece[] {
  const runs = diff(tokens(before), tokens(after)).map((run) => ({ kind: run.kind, text: run.items.join('') }));

  // Spaces between two changes join them: a removal and an addition each, not a scatter of words.
  const joined: Piece[] = [];
  for (let i = 0; i < runs.length; i++) {
    const run = runs[i]!;
    const prev = joined.at(-1);
    const next = runs[i + 1];
    if (run.kind === 'same' && /^\s+$/.test(run.text) && prev && prev.kind !== 'same' && next && next.kind !== 'same') {
      joined.push({ kind: 'del', text: run.text }, { kind: 'add', text: run.text });
      continue;
    }

    joined.push(run);
  }

  // Neighbouring changes become one removal followed by one addition.
  const pieces: Piece[] = [];
  for (let i = 0; i < joined.length; ) {
    if (joined[i]!.kind === 'same') {
      pieces.push(joined[i]!);
      i++;
      continue;
    }

    let removed = '';
    let added = '';
    while (i < joined.length && joined[i]!.kind !== 'same') {
      if (joined[i]!.kind === 'del') {
        removed += joined[i]!.text;
      } else {
        added += joined[i]!.text;
      }

      i++;
    }

    if (removed) {
      pieces.push({ kind: 'del', text: removed });
    }

    if (added) {
      pieces.push({ kind: 'add', text: added });
    }
  }

  return pieces;
}

/** Whether marking words helps: the two texts share a word. Two unrelated values read better side by side, unmarked. */
export function sharesWords(pieces: readonly Piece[]): boolean {
  return pieces.some((piece) => piece.kind === 'same' && /[\p{L}\p{N}]/u.test(piece.text));
}

const HTML_TOKENS = /<[^>]*>|[^<]+/g;

/**
 * Two pieces of rich text (as the server sanitized them) as one, with words added inside `<ins>` and words removed
 * inside `<del>`. Tags compare as a whole; a tag only the new text has is kept and one only the old text had is
 * dropped, so the result has the new text's structure. Text keeps its entities as the server wrote them.
 */
export function markHtml(before: string, after: string): string {
  const split = (html: string) => (html.match(HTML_TOKENS) ?? []).flatMap((part) => (part.startsWith('<') ? [part] : tokens(part)));
  const runs = diff(split(before), split(after));
  let html = '';
  for (const run of runs) {
    if (run.kind === 'same') {
      html += run.items.join('');
      continue;
    }

    const tag = run.kind === 'add' ? 'ins' : 'del';
    let words = '';
    const flush = () => {
      if (/\S/.test(words)) {
        html += `<${tag}>${words}</${tag}>`;
      } else if (run.kind === 'add') {
        html += words;
      }

      words = '';
    };
    for (const item of run.items) {
      if (item.startsWith('<')) {
        flush();
        if (run.kind === 'add') {
          html += item;
        }
      } else {
        words += item;
      }
    }

    flush();
  }

  return html;
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
~~~~

Expected:

~~~~text
      Tests  1098 passed (1098)
All files pass linting.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/api/types.ts client/src/app/audit/audit.service.ts client/src/app/audit/save-detail-model.spec.ts client/src/app/audit/save-detail-model.ts client/src/app/audit/save-view.spec.ts
git add client/src/app/audit/save-view.ts client/src/app/audit/testing.ts client/src/app/audit/word-diff.spec.ts client/src/app/audit/word-diff.ts
git commit -q -F - <<'EOF'
feat(client): words added and removed, and each save in words

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 2: The History view under a record's plate

Decision 184. The parts both logs share (the lamps, an entry, the days, an entry opened and its values), Record | History, the filters and the view; the routes, and the record page's `view`.

**Files:**
- Create: `client/src/app/audit/mark.ts`, `save-entry.ts`, `save-days.ts`, `save-detail.ts`, `ledger.ts`, `value-diff.ts`, `rows-diff.ts`, `save-facts.ts` (all in `client/src/app/audit/`); `client/src/app/history/record-views.ts`, `history-filters.ts`, `record-history.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/records/record-page.ts`, `client/src/app/records/record-page.html`, `client/src/styles/tokens.css`
- Test: `client/src/app/history/record-history.spec.ts` (new), `client/src/app/records/record-page.spec.ts`, `client/src/app/records/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/history/record-history.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { RecordHistory as History } from '../api/types';
import { HARBOR, NOW, at, event, history, save } from '../audit/testing';
import { record } from '../records/testing';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { RecordHistory } from './record-history';

/** The record page's place for the History view: the routed screen, with the record. */
@Component({
  selector: 'app-history-host',
  imports: [RecordHistory],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-record-history [record]="harbor" />`,
})
class HistoryHost {
  protected readonly harbor = record({ id: HARBOR, name: 'Harbor HR', classCode: 'A' });
}

describe('the History view', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'systems/:id/history', component: HistoryHost }]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: LookupsService, useValue: { label: (_: string, code: string) => ({ PRD: 'Production', DEV: 'Development' })[code] ?? code } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function step(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  function request(check: (r: TestRequest['request']) => boolean = () => true): TestRequest {
    return http.expectOne((r) => r.url === `/api/v1/records/${HARBOR}/history` && check(r));
  }

  async function open(query = '', answer: History = history()) {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/systems/${HARBOR}/history${query}`);
    await step();
    request().flush(answer);
    await step();
    return { harness, page: harness.fixture.nativeElement as HTMLElement };
  }

  const entries = (page: HTMLElement) => [...page.querySelectorAll('app-save-entry')].map((e) => words(e.querySelector('.hent__sum')));

  it('lists the record’s saves by day, newest first and the newest open, beside the kinds and their counts', async () => {
    const { page } = await open();

    expect(words(page.querySelector('.rview'))).toBe('Record History 214 Harbor HR and everything under it, newest first');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · History Harbor HR and everything under it 214 saves since Mar 14, 2023');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 3 of 214 saves');
    expect([...page.querySelectorAll('.krow')].map((k) => words(k))).toEqual([
      'A This system , 96 saves',
      'Components 4, and 1 archived , 61 saves',
      'Knowledge entries , 23 saves',
      'Attachments , 9 saves',
      'Links From it and to it , 7 saves',
      'Reviews , 11 saves',
      'Secrets Set, cleared and viewed , 5 saves',
      'Exports , 2 saves',
    ]);
    expect([...page.querySelectorAll('.tday')].map((d) => words(d))).toEqual(['Today Saturday, October 10 · 2 saves', 'Yesterday Friday, October 9 · 1 save']);
    expect(entries(page)).toEqual(['Replaced the value of svc_harbor_sftp', 'Changed Long description, Servers and 4 more', 'Exported the on-call summary as a PDF']);
    const first = page.querySelector('app-save-entry')!;
    expect(first.querySelector('.hent__sum')?.getAttribute('aria-expanded')).toBe('true');
    expect(words(first.querySelector('.hdet__head'))).toBe('Saved at 14:07:22 · Secret value');
    expect(words(page.querySelector('.reg__foot'))).toBe('Older saves go back to Mar 14, 2023. Show more');
  });

  it('opens and closes a save from its sentence', async () => {
    const { page } = await open();
    const second = page.querySelectorAll('app-save-entry')[1]!;

    second.querySelector<HTMLButtonElement>('.hent__sum')!.click();
    await step();

    expect(second.querySelector('.hent__sum')?.getAttribute('aria-expanded')).toBe('true');
    expect(words(second.querySelector('.hdet__head'))).toBe('Saved at 14:05:12 · 6 fields in one save · Labels from Vended System v3');
    expect([...second.querySelectorAll('.lf__name')].map((n) => words(n))).toEqual(['Long description', 'Servers', 'Contract number', 'License count', 'License model', 'svc_harbor_sftp · Expires']);
    expect(words(second.querySelector('.tdiff__more'))).toBe('1 server unchanged: hrapp-p01.');
    expect(second.querySelector('.rdiff__body ins')?.textContent).toBe(' in its Central US region');
    second.querySelector<HTMLButtonElement>('.hent__sum')!.click();
    await step();
    expect(second.querySelector('.hent__det')?.hasAttribute('hidden')).toBe(true);
  });

  it('keeps its filters in the address and asks for what they say', async () => {
    const { page } = await open('?kind=components,links&person=dwhitfield&from=2026-10-04&to=2026-10-10');

    const router = TestBed.inject(Router);
    expect(words(page.querySelector('.tlog__chips'))).toBe('What: Components, Links Who: Dana Whitfield When: Last 7 days Clear all');
    expect(page.querySelector('.quick [aria-pressed="true"]')?.textContent?.trim()).toBe('7 days');

    page.querySelectorAll<HTMLButtonElement>('.hgrp__k .linkbtn')[1]!.click();
    await step();
    expect(router.url).toBe(`/systems/${HARBOR}/history?kind=record&person=dwhitfield&from=2026-10-04&to=2026-10-10`);
    const asked = request((r) => r.params.getAll('kind')?.join() === 'record');
    expect([asked.request.params.get('userName'), asked.request.params.get('from'), asked.request.params.get('to'), asked.request.params.get('take')]).toEqual([
      'dwhitfield',
      new Date(2026, 9, 4).toISOString(),
      new Date(2026, 9, 11).toISOString(),
      '15',
    ]);
    asked.flush(history({ matching: 1, saves: [history().saves[0]!], next: null }));
    await step();
    expect(words(page.querySelector('.tlog__pos'))).toBe('1 save matches');

    const select = page.querySelector<HTMLSelectElement>('#h-person')!;
    select.value = 'vitals';
    select.dispatchEvent(new Event('change'));
    await step();
    const vitals = request();
    expect([vitals.request.params.get('who'), vitals.request.params.get('userName')]).toEqual(['automatic', null]);
    vitals.flush(history());
  });

  it('shows more, older saves at the end of the page', async () => {
    const { page } = await open();

    page.querySelector<HTMLButtonElement>('.reg__foot .btn')!.click();
    await step();
    request((r) => r.params.get('before') === at(10, 9, 16, 20, 5)).flush(
      history({ saves: [save(at(9, 30, 16, 45, 30), [event({ entityType: 'Component', action: 'archive', entityId: 'x', recordId: 'x', what: 'Legacy SFTP relay', kind: 'components' })])], next: null }),
    );
    await step();

    expect(entries(page).at(-1)).toBe('Archived Legacy SFTP relay');
    expect(words(page.querySelector('.reg__foot'))).toBe('That’s everything, back to Mar 14, 2023.');
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 4 of 214 saves');
  });

  it('says when nothing matches, and clears the filters', async () => {
    const { page } = await open('?kind=exports&person=dwhitfield', history({ matching: 0, saves: [], next: null }));

    expect(words(page.querySelector('.regmsg'))).toBe(
      'Nothing matches these filters No saves in Harbor HR’s history are exports by Dana Whitfield at any time. The history is complete back to Mar 14, 2023, so the filters are the only thing hiding anything. Anyone Clear all filters',
    );
    [...page.querySelectorAll<HTMLButtonElement>('.regmsg .btn')].at(-1)!.click();
    await step();
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR}/history`);
    request().flush(history());
  });

  it('says a new record has nothing else yet', async () => {
    const created = save(at(10, 10, 13, 20, 8), [event({ entityType: 'System', action: 'create', kind: 'record' })]);
    const { page } = await open('', history({ total: 1, matching: 1, saves: [created], next: null, firstAt: created.at }));

    expect(words(page.querySelector('.firstonly'))).toBe('0 Nothing else has happened to Harbor HR yet. Every change from now on appears here: who made it, when, and what each field was before.');
    expect(words(page.querySelector('.reg__foot'))).toBe('That’s everything since it was created.');
  });

  it('says when it didn’t load, and tries again', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(`/systems/${HARBOR}/history`);
    await step();
    request().flush({ title: 'Server error' }, { status: 500, statusText: 'Server Error' });
    await step();
    const page = harness.fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.regmsg h3'))).toBe('The history didn’t load');
    page.querySelector<HTMLButtonElement>('.regmsg .btn')!.click();
    await step();
    request().flush(history());
    await step();
    expect(entries(page)).toHaveLength(3);
  });
});
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordReminders, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
~~~~

with:

~~~~ts
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordReminders, RecordResponse } from '../api/types';
import { history as historyOf } from '../audit/testing';
import { AuthService } from '../auth/auth.service';
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('.plate__foot a.stag')?.getAttribute('href')).toContain('#sec-panel-reminders');
  });
~~~~

with:

~~~~ts
    expect(page.querySelector('.plate__foot a.stag')?.getAttribute('href')).toContain('#sec-panel-reminders');
  });

  it('has two views under the plate: the record, and its history', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    const views = [...page.querySelectorAll<HTMLAnchorElement>('.rview a')];
    expect(views.map((a) => [words(a), a.getAttribute('aria-current'), a.getAttribute('href')])).toEqual([
      ['Record', 'page', `/systems/${HARBOR_ID}`],
      ['History', null, `/systems/${HARBOR_ID}/history`],
    ]);
  });

  it('shows the History view under the plate at /systems/{id}/history', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/history`);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(HARBOR_ENTRIES);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush(HARBOR_LINKS);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([diagram]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders());
    await vi.waitFor(() => http.expectOne((r) => r.url === `/api/v1/records/${HARBOR_ID}/history`).flush(historyOf()), { interval: 1 });
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(TestBed.inject(Title).getTitle()).toBe('History · Harbor HR · VITALS');
    expect(page.querySelector('.rview a[aria-current="page"]')?.textContent?.trim()).toMatch(/^History/);
    expect(page.querySelector('.record')).toBeNull();
    expect(words(page.querySelector('.tlog__pos'))).toBe('Showing 3 of 214 saves');
  });
~~~~

In `client/src/app/records/testing.ts`, replace:

~~~~ts
      { path: 'systems/:id', component: RecordPage, data: { kind: 'system' } },
      { path: 'components/:id', component: RecordPage, data: { kind: 'component' } },
~~~~

with:

~~~~ts
      { path: 'systems/:id', component: RecordPage, data: { kind: 'system' } },
      { path: 'systems/:id/history', component: RecordPage, data: { kind: 'system', view: 'history' } },
      { path: 'components/:id', component: RecordPage, data: { kind: 'component' } },
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npx ng test --watch=false --include 'src/app/{history,records}/*.spec.ts' 2>&1 | grep -oE "TS[0-9]+: [^[]+" | sort -u | head -3)
~~~~

Expected:

~~~~text
TS2307: Cannot find module './record-history' or its corresponding type declarations.
~~~~

- [ ] **Step 3: The parts, the view and its routes**

In `client/src/app/app.routes.ts`, replace:

~~~~ts

/** A system's page and a component's page are one screen, told which kind they show; so are their edit pages. */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
~~~~

with:

~~~~ts

/**
 * A system's page and a component's page are one screen, told which kind they show, and which of its two views (the
 * record, or its history); so are their edit pages.
 */
const recordPage = () => import('./records/record-page').then((m) => m.RecordPage);
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
~~~~

with:

~~~~ts
      { path: 'systems/:id', loadComponent: recordPage, data: { kind: 'system' }, title: 'System', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/history', loadComponent: recordPage, data: { kind: 'system', view: 'history' }, title: 'History' },
      { path: 'systems/:id/edit', loadComponent: editPage, data: { kind: 'system' }, title: 'Edit system', canDeactivate: [unsavedChangesGuard] },
      { path: 'systems/:id/template-update', loadComponent: templateUpdate, data: { kind: 'system' }, title: 'Template update' },
      { path: 'components/:id', loadComponent: recordPage, data: { kind: 'component' }, title: 'Component', canDeactivate: [unsavedChangesGuard] },
      { path: 'components/:id/history', loadComponent: recordPage, data: { kind: 'component', view: 'history' }, title: 'History' },
      { path: 'components/:id/edit', loadComponent: editPage, data: { kind: 'component' }, title: 'Edit component', canDeactivate: [unsavedChangesGuard] },
~~~~

Create `client/src/app/audit/ledger.ts`:

~~~~ts
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CopyButton } from '../shared/copy-button';
import { Icon } from '../shared/icon';
import { RowsDiff } from './rows-diff';
import type { LedgerRow, LedgerValue } from './save-detail-model';
import { ValueDiff } from './value-diff';

/**
 * The ledger (the samples' `.ledger`): a row per field, by its section and label, before and after with a copy button
 * each; long text, lists, tables and secrets across the full width. A save that created something lists what it was
 * created with. At phone width it stacks: the field, then before and after.
 */
@Component({
  selector: 'app-ledger',
  imports: [CopyButton, Icon, NgTemplateOutlet, RowsDiff, ValueDiff],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <table class="ledger">
      <caption class="sr-only">{{ caption() }}</caption>
      <colgroup><col class="c-field" /><col /><col class="c-arrow" /><col /></colgroup>
      <thead>
        @if (created()) {
          <tr><th scope="col">Field</th><th scope="col" colspan="3">Value when created</th></tr>
        } @else {
          <tr><th scope="col">Field</th><th scope="col">Before</th><th scope="col"><span class="sr-only">Changed to</span></th><th scope="col">After</th></tr>
        }
      </thead>
      <tbody>
        @for (row of rows(); track $index) {
          @switch (row.kind) {
            @case ('version') {
              <tr class="lw-head"><th scope="colgroup" colspan="4"><span class="lf"><span class="lf__path">Template</span><span class="lf__name">Version</span></span></th></tr>
              <tr class="lw-body">
                <td colspan="4">
                  <span class="tver"><span class="tver__k">{{ row.template }}</span><span class="tver__v"><span class="old">v{{ row.from }}</span><app-icon name="arrow" size="xs" /><span>v{{ row.to }}</span></span></span>
                </td>
              </tr>
            }
            @case ('short') {
              <tr>
                <th scope="row"><ng-container *ngTemplateOutlet="fieldName; context: { $implicit: row }" /></th>
                <td data-label="Before"><ng-container *ngTemplateOutlet="value; context: { $implicit: row.old, side: 'old', field: row }" /></td>
                <td class="c-arrow-cell" aria-hidden="true"><app-icon name="arrow" size="xs" /></td>
                <td data-label="After"><ng-container *ngTemplateOutlet="value; context: { $implicit: row.new, side: 'new', field: row }" /></td>
              </tr>
            }
            @case ('given') {
              <tr>
                <th scope="row"><ng-container *ngTemplateOutlet="fieldName; context: { $implicit: row }" /></th>
                <td data-label="Value" colspan="3"><ng-container *ngTemplateOutlet="value; context: { $implicit: row.value, side: 'given', field: row }" /></td>
              </tr>
            }
            @default {
              <tr class="lw-head"><th scope="colgroup" colspan="4"><ng-container *ngTemplateOutlet="fieldName; context: { $implicit: row }" /></th></tr>
              <tr class="lw-body">
                <td colspan="4">
                  @switch (row.kind) {
                    @case ('rich') {
                      <app-value-diff [before]="row.old" [after]="row.new" [html]="row.html" [label]="row.name[0]?.text ?? 'the text'" />
                    }
                    @case ('rows') {
                      <app-rows-diff [rows]="row.rows" [label]="row.name[0]?.text ?? 'rows'" />
                    }
                    @case ('sealed') {
                      <div class="sealedrow">
                        <span class="chg chg--{{ row.chip }}">{{ row.chipText }}</span>
                        <span class="sealed"><app-icon name="lock" size="xs" /><span aria-hidden="true">••••••••••••</span><span class="sr-only">Value not shown</span></span>
                        <span class="sealednote">{{ row.note }}</span>
                      </div>
                    }
                  }
                </td>
              </tr>
            }
          }
        }
      </tbody>
    </table>

    <ng-template #fieldName let-row>
      <span class="lf">
        @if (row.path) {
          <span class="lf__path">{{ row.path }}</span>
        }
        <span class="lf__name">
          @for (part of row.name; track $index) {
            @if (part.mono) {
              <span class="mono">{{ part.text }}</span>
            } @else {
              {{ part.text }}
            }
          }
        </span>
        @if (row.type) {
          <span class="lf__type">{{ row.type }}</span>
        }
      </span>
    </ng-template>

    <ng-template #value let-v let-side="side" let-field="field">
      @if (isAbsent(v)) {
        <span class="lv lv--none"><span class="lv__t">{{ v }}</span></span>
      } @else {
        @let value = asValue(v);
        <span class="lv" [class.lv--old]="side === 'old'" [class.lv--new]="side !== 'old'">
          <span class="lv__t wd" [class.mono]="value.mono">
            @if (value.ladder) {
              <span class="rlstep"><span class="rl" aria-hidden="true"><i [class.on]="value.ladder > 0">R</i><i [class.on]="value.ladder > 1">E</i><i [class.on]="value.ladder > 2">A</i></span>{{ value.text }}</span>
            } @else if (value.html) {
              <span class="rte" [innerHTML]="value.html"></span>
            } @else if (value.pieces) {
              <!-- On one line: spaces between the pieces would read as spaces in the text. -->
              <span>@for (piece of value.pieces; track $index) {@switch (piece.kind) {@case ('del') {<del>{{ piece.text }}</del>}@case ('add') {<ins>{{ piece.text }}</ins>}@default {<span>{{ piece.text }}</span>}}}</span>
            } @else {
              {{ value.shown ?? value.text }}
            }
            @if (value.sub) {
              <span class="lv__sub">{{ value.sub }}</span>
            }
          </span>
          <app-copy-button [value]="value.text" [label]="nameOf(field) + (side === 'old' ? ' before' : side === 'new' ? ' after' : '')" />
        </span>
      }
    </ng-template>
  `,
  styles: `
    .ledger { width: 100%; border-collapse: separate; border-spacing: 0; table-layout: fixed; background: var(--c-raised); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); font-size: var(--fs-md); }
    .c-field { width: var(--led-field); }
    .c-arrow { width: var(--led-arrow); }
    thead th { padding: var(--s-2) var(--s-3); text-align: left; white-space: nowrap; font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); border-bottom: var(--line) solid var(--c-hairline); }
    tbody th, tbody td { padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); vertical-align: top; text-align: left; font-weight: 400; }
    tbody tr:last-child > * { border-bottom: 0; }
    .c-arrow-cell { padding-left: 0; padding-right: 0; text-align: center; color: var(--c-steel); }
    tr.lw-head > th { border-bottom: 0; padding-bottom: var(--s-1); }
    tr.lw-head .lf { flex-direction: row; flex-wrap: wrap; align-items: baseline; gap: var(--s-0) var(--s-2); }
    tr.lw-head .lf__path::after { content: " ›"; }
    tr.lw-body > td { padding-top: var(--s-2); }
    .lf { display: flex; flex-direction: column; gap: var(--s-0); min-width: 0; }
    .lf__path { font: 600 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    .lf__name { font-weight: 600; overflow-wrap: anywhere; }
    .mono { font-size: var(--fs-mono); }
    .lf__type { font-size: var(--fs-xs); color: var(--c-steel); }
    .lv { display: flex; align-items: flex-start; gap: var(--s-1); min-width: 0; }
    .lv__t { min-width: 0; overflow-wrap: anywhere; padding-top: var(--s-0); }
    .lv--old .lv__t { color: var(--c-steel); }
    .lv--new .lv__t { color: var(--c-ink); font-weight: 600; }
    .lv--none .lv__t { color: var(--c-steel); font-style: italic; }
    .lv__sub { display: block; font-size: var(--fs-xs); color: var(--c-steel); font-weight: 400; }
    .wd ins { text-decoration: underline var(--line-2) var(--c-go); text-underline-offset: 3px; background: var(--c-go-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .wd del { text-decoration: line-through var(--line-2) var(--c-red); background: var(--c-red-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .rlstep { display: inline-flex; align-items: center; gap: var(--s-2); font-weight: 600; }
    .sealedrow { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-2) var(--s-3); }
    .sealed { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h-sm); padding: 0 var(--s-3); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-code-bg); font: 500 var(--fs-mono)/1 var(--f-mono); letter-spacing: 0.08em; }
    .sealednote { flex: 1 1 260px; font-size: var(--fs-sm); color: var(--c-steel); max-width: var(--prose-w); }
    .chg { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .chg::before { content: ""; width: var(--s-2); height: var(--s-2); flex: none; background: var(--c-amber); }
    .chg--add::before { background: var(--c-go); }
    .chg--del::before { background: var(--c-red); }
    .tver { display: inline-flex; align-items: stretch; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; }
    .tver__k { display: flex; align-items: center; padding: 0 var(--s-2); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .tver__v { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-3); background: var(--c-raised); font: 700 var(--fs-xl)/1 var(--f-label); }
    .tver__v .old { color: var(--c-steel); }
    @media (max-width: 760px) {
      .ledger, tbody, tr, th, td { display: block; width: 100%; }
      colgroup, thead, .c-arrow-cell { display: none; }
      tbody tr { padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); }
      tbody th, tbody td { padding: 0; border: 0 !important; }
      tbody th { margin-bottom: var(--s-2); }
      td[data-label] { display: grid; grid-template-columns: var(--s-9) minmax(0, 1fr); gap: var(--s-2); padding: var(--s-1) 0; }
      td[data-label]::before { content: attr(data-label); font: 600 var(--fs-2xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    }
  `,
})
export class Ledger {
  readonly rows = input.required<readonly LedgerRow[]>();
  readonly created = input(false);
  readonly caption = input('');
  readonly log = input(false);

  protected isAbsent(value: LedgerValue | string): value is string {
    return typeof value === 'string';
  }

  protected asValue(value: LedgerValue | string): LedgerValue {
    return typeof value === 'string' ? { text: value } : value;
  }

  protected nameOf(row: { readonly name?: readonly { readonly text: string }[] }): string {
    return (row.name ?? []).map((p) => p.text).join('');
  }
}
~~~~

Create `client/src/app/audit/mark.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { Mark } from './save-view';

/**
 * The lamp on a save's spine (the samples' `.mk`): what kind of thing happened, as Recent activity marks it. Green for
 * something added, an outline for a change, amber for a secret viewed, ink for a review, hatched for archived, blue for
 * an export; for sign-in activity, a green ring in, a dashed box out, red for a failure, and a doubled box for the clean-up.
 */
@Component({
  selector: 'app-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true', '[class]': '"mk mk--" + kind()' },
  template: '',
  styles: `
    :host { position: relative; z-index: 1; display: inline-block; flex: none; width: var(--mk); height: var(--mk); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    :host(.mk--create) { background: var(--c-go); border-color: var(--c-go); }
    :host(.mk--update) { background: var(--c-raised); border-color: var(--c-ink); }
    :host(.mk--review) { background: var(--c-ink); }
    :host(.mk--reveal) { background: var(--c-amber); border-color: var(--c-amber-line); }
    :host(.mk--archive) { background: repeating-linear-gradient(-45deg, var(--c-ink) 0 var(--line), var(--c-raised) var(--line) var(--s-1)); }
    :host(.mk--export) { background: var(--c-link); border-color: var(--c-link); }
    :host(.mk--in) { background: var(--c-go-soft); border: var(--line-2) solid var(--c-go); }
    :host(.mk--out) { background: var(--c-raised); border: var(--line) dashed var(--c-steel); }
    :host(.mk--fail) { background: var(--c-red); border-color: var(--c-red); }
    :host(.mk--prune) { background: var(--c-raised); border: var(--line) dashed var(--c-ink); box-shadow: inset 0 0 0 var(--line) var(--c-raised), inset 0 0 0 var(--s-1) var(--c-hairline-strong); }
    @media (forced-colors: active) {
      :host { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; }
      :host(.mk--update), :host(.mk--out), :host(.mk--prune) { background: Canvas; }
    }
  `,
})
export class MarkLamp {
  readonly kind = input.required<Mark>();
}
~~~~

Create `client/src/app/audit/rows-diff.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CopyButton } from '../shared/copy-button';
import type { RowsChange } from './save-detail-model';

/**
 * A list or a table (the audit history spec, 3.1): the rows added, changed and removed, each marked at its left edge and
 * by a word, the changed cells before and after, a copy button per row; then the rows that didn't change, by name.
 */
@Component({
  selector: 'app-rows-diff',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = rows();
    <table class="tdiff">
      <caption class="sr-only">{{ label() }}: the rows added, changed and removed</caption>
      <thead>
        <tr>
          <th scope="col">Change</th>
          @for (column of r.columns; track column.key) {
            <th scope="col">{{ column.label }}</th>
          }
          <th scope="col"><span class="sr-only">Copy</span></th>
        </tr>
      </thead>
      <tbody>
        @for (line of r.lines; track $index) {
          <tr [class]="'is-' + line.change">
            <td><span class="chg chg--{{ line.change === 'chg' ? 'mod' : line.change }}">{{ line.change === 'add' ? 'Added' : line.change === 'del' ? 'Removed' : 'Changed' }}</span></td>
            @for (cell of line.cells; track $index; let i = $index) {
              <td [attr.data-label]="r.columns[i]?.label">
                @if (cell.old !== undefined) {
                  <span class="cellchg wd"><del [class.mono]="cell.mono">{{ cell.old || '—' }}</del><ins [class.mono]="cell.mono">{{ cell.text || '—' }}</ins></span>
                } @else {
                  <span [class.mono]="cell.mono" [class.same]="cell.same">{{ cell.text }}</span>
                }
              </td>
            }
            <td><app-copy-button [value]="line.copy" [label]="'this row of ' + label()" /></td>
          </tr>
        }
      </tbody>
    </table>
    @if (r.unchanged.length > 0) {
      <p class="tdiff__more">{{ r.unchanged.length === 1 ? '1 ' + r.noun : r.unchanged.length + ' ' + r.nouns }} unchanged: {{ unchanged() }}.</p>
    }
  `,
  styles: `
    .tdiff { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); }
    th { padding: 0 var(--s-2) var(--s-2); text-align: left; white-space: nowrap; font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    td { padding: var(--s-2); border-top: var(--line) solid var(--c-hairline); vertical-align: top; }
    td:first-child { width: 1%; white-space: nowrap; padding-left: var(--s-3); }
    td:last-child { width: 1%; padding-right: 0; }
    tr.is-add td:first-child { box-shadow: inset var(--line-3) 0 0 var(--c-go); }
    tr.is-del td:first-child { box-shadow: inset var(--line-3) 0 0 var(--c-red); }
    tr.is-chg td:first-child { box-shadow: inset var(--line-3) 0 0 var(--c-amber); }
    tr.is-del td:not(:first-child):not(:last-child) > span { color: var(--c-steel); text-decoration: line-through var(--c-red); }
    .mono { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; word-break: break-all; }
    .cellchg { display: flex; flex-direction: column; align-items: flex-start; gap: var(--s-0); }
    .wd ins { text-decoration: underline var(--line-2) var(--c-go); background: var(--c-go-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .wd del { text-decoration: line-through var(--line-2) var(--c-red); background: var(--c-red-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .same { color: var(--c-steel); }
    .chg { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .chg::before { content: ""; width: var(--s-2); height: var(--s-2); flex: none; background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .chg--add::before { background: var(--c-go); border-color: var(--c-go); }
    .chg--del::before { background: var(--c-red); border-color: var(--c-red); }
    .tdiff__more { margin-top: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    @media (max-width: 760px) {
      .tdiff, tbody, tr, td { display: block; width: 100% !important; }
      thead { display: none; }
      tr { position: relative; padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); }
      td, td:first-child { padding: var(--s-0) 0; border: 0; box-shadow: none !important; white-space: normal; }
      td[data-label] { display: grid; grid-template-columns: var(--s-9) minmax(0, 1fr); gap: var(--s-2); }
      td[data-label]::before { content: attr(data-label); font: 600 var(--fs-2xs)/1.8 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
      td:last-child { position: absolute; top: var(--s-1); right: 0; width: auto !important; }
    }
    @media (forced-colors: active) { .chg::before { forced-color-adjust: none; background: CanvasText; } tr td:first-child { border-left: var(--line-3) solid CanvasText; } }
  `,
})
export class RowsDiff {
  readonly rows = input.required<RowsChange>();

  /** The field's label, for the table's caption and the copy buttons. */
  readonly label = input('the list');

  /** The unchanged rows by name: all of them up to six, then five and how many more. */
  protected unchanged(): string {
    const names = this.rows().unchanged;
    if (names.length > 6) {
      return `${names.slice(0, 5).join(', ')} and ${names.length - 5} more`;
    }

    return names.length === 1 ? names[0]! : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
  }
}
~~~~

Create `client/src/app/audit/save-days.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { CLOCK } from '../shared/dates';
import { SaveEntry } from './save-entry';
import { type SaveContext, type SaveView, localDay } from './save-view';

/** One day of saves: its heading, and its saves on the spine. */
interface Day {
  readonly day: string;
  readonly label: string;
  readonly sub: string;
  readonly saves: readonly SaveView[];
}

const weekday = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric' });

/**
 * Saves by day, newest first (the audit history spec, 3.1): a heading for each local day ("Today", "Yesterday", then
 * "Thursday, October 8"), with how many saves it has, then its saves on the spine.
 */
@Component({
  selector: 'app-save-days',
  imports: [SaveEntry],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (day of days(); track day.day) {
      <h3 class="tday">{{ day.label }}<span>{{ day.sub }}</span></h3>
      <div class="tl" role="list">
        @for (view of day.saves; track view.key) {
          <app-save-entry [view]="view" [ctx]="ctx()" [open]="open().has(view.key)" [id]="prefix() + '-' + idOf(view.key)" (toggled)="toggled.emit(view.key)" />
        }
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    .tday { display: flex; align-items: baseline; gap: var(--s-1) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .tday span { font: 400 var(--fs-xs)/1.2 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); }
    .tl + .tday { border-top: var(--line) solid var(--c-hairline); }
    @media (max-width: 760px) { .tday { padding: var(--s-2) var(--s-3); } }
  `,
})
export class SaveDays {
  private readonly now = inject(CLOCK);

  readonly views = input.required<readonly SaveView[]>();
  readonly ctx = input.required<SaveContext>();
  readonly open = input<ReadonlySet<string>>(new Set());

  /** Starts each entry's id ("h" in a history, "a" in the Audit log). */
  readonly prefix = input('h');

  readonly toggled = output<string>();

  protected readonly days = computed<Day[]>(() => {
    const now = this.now();
    const today = localDay(now);
    const yesterday = localDay(new Date(now.getFullYear(), now.getMonth(), now.getDate() - 1));
    const days: Day[] = [];
    for (const view of this.views()) {
      const last = days.at(-1);
      if (last?.day === view.day) {
        (last.saves as SaveView[]).push(view);
      } else {
        days.push({ day: view.day, label: '', sub: '', saves: [view] });
      }
    }

    return days.map((d) => {
      const [y, m, dd] = d.day.split('-').map(Number);
      const date = new Date(y!, m! - 1, dd!);
      const name = `${weekday.format(date)}${y !== now.getFullYear() ? `, ${y}` : ''}`;
      const count = `${d.saves.length} ${d.saves.length === 1 ? 'save' : 'saves'}`;
      const near = d.day === today ? 'Today' : d.day === yesterday ? 'Yesterday' : null;
      return { ...d, label: near ?? name, sub: near ? `${name} · ${count}` : count };
    });
  });

  /** A save's key as an element id: letters, digits and dashes. */
  protected idOf(key: string): string {
    return key.replace(/[^A-Za-z0-9]+/g, '-');
  }
}
~~~~

Create `client/src/app/audit/save-detail.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { AuditSave } from '../api/types';
import { LookupsService } from '../shared/lookups.service';
import { Ledger } from './ledger';
import { SaveFacts } from './save-facts';
import { detailOf } from './save-detail-model';
import type { SaveContext } from './save-view';

/**
 * An opened save (the audit history spec, 3.1): when it was saved and what it covers, a link to what it changed while
 * it exists, and then the ledger of its fields, a sentence for an action, or a few facts.
 */
@Component({
  selector: 'app-save-detail',
  imports: [Ledger, RouterLink, SaveFacts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let d = detail();
    <p class="hdet__head">
      @for (bit of d.head; track $index) {
        @if (!$first) {
          <span class="sep" aria-hidden="true">·</span>
        }
        <span>{{ bit }}</span>
      }
      @if (d.end; as end) {
        <span class="hdet__end"><a [routerLink]="end.link">{{ end.text }}</a></span>
      }
    </p>
    @for (block of d.blocks; track $index) {
      @switch (block.kind) {
        @case ('ledger') {
          <app-ledger [rows]="block.rows" [created]="block.created" [caption]="block.caption" [log]="ctx().mode === 'log'" />
        }
        @case ('facts') {
          <app-save-facts [facts]="block.facts" />
        }
        @case ('say') {
          <div class="hsay">
            @for (line of block.lines; track $index) {
              <p>
                @for (part of line; track $index) {
                  @if (part.link) {
                    <a [routerLink]="part.link">{{ part.text }}</a>
                  } @else if (part.bold) {
                    <b>{{ part.text }}</b>
                  } @else if (part.mono) {
                    <span class="mono">{{ part.text }}</span>
                  } @else {
                    {{ part.text }}
                  }
                }
              </p>
            }
            @if (block.note) {
              <p class="rlog__note">{{ block.note }}</p>
            }
          </div>
        }
        @case ('help') {
          <p class="help">{{ block.text }}</p>
        }
      }
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .hdet__head { display: flex; flex-wrap: wrap; align-items: baseline; gap: var(--s-1) var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .sep { color: var(--c-hairline-strong); }
    .hdet__head a { font-weight: 600; }
    .hdet__end { margin-left: auto; }
    .hsay { display: flex; flex-direction: column; gap: var(--s-2); max-width: var(--prose-w); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); font-size: var(--fs-md); }
    .hsay a { font-weight: 600; }
    .rlog__note { margin: 0; color: var(--c-ink); }
    .rlog__note::before { content: "“"; color: var(--c-steel); }
    .rlog__note::after { content: "”"; color: var(--c-steel); }
    .hsay .mono { font-size: var(--fs-mono); }
    @media (max-width: 520px) { .hdet__end { margin-left: 0; flex-basis: 100%; } }
    @media (forced-colors: active) { .hsay { border: var(--line-2) solid CanvasText; } }
  `,
})
export class SaveDetail {
  private readonly lookups = inject(LookupsService);

  readonly save = input.required<AuditSave>();
  readonly ctx = input.required<SaveContext>();

  protected readonly detail = computed(() =>
    detailOf(this.save(), this.ctx(), (category, code) => this.lookups.label(category as Parameters<LookupsService['label']>[0], code)),
  );
}
~~~~

Create `client/src/app/audit/save-entry.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../shared/icon';
import { MarkLamp } from './mark';
import { SaveDetail } from './save-detail';
import type { SaveContext, SaveView } from './save-view';

/**
 * One save on the spine (the samples' `.hent`): the time, the lamp, what happened (a button that opens it), what it was
 * about, and who; opened, its detail under it. The whole row is the save; only its sentence and the chevron open it.
 */
@Component({
  selector: 'app-save-entry',
  imports: [Icon, MarkLamp, RouterLink, SaveDetail],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { role: 'listitem', class: 'hent', '[class.is-open]': 'open()', '[id]': 'id()' },
  template: `
    @let v = view();
    <span class="hent__when">{{ v.time }}</span>
    <span class="hent__spine"><app-mark [kind]="v.mark" /></span>
    <div class="hent__main">
      <button class="hent__sum" type="button" [attr.aria-expanded]="open()" [attr.aria-controls]="id() + '-d'" [id]="id() + '-s'" (click)="toggled.emit()">
        @for (part of v.summary; track $index) {
          @if (part.mono) {
            <span class="mono">{{ part.text }}</span>
          } @else {
            {{ part.text }}
          }
        }
      </button>
      <p class="hent__meta">
        @for (part of v.meta; track $index) {
          @switch (part.kind) {
            @case ('tag') { <span class="kind">{{ part.text }}</span> }
            @case ('area') { <span class="areatag">{{ part.text }}</span> }
            @case ('link') { <a [routerLink]="part.link">{{ part.text }}</a> }
            @case ('sep') { <span class="sep" aria-hidden="true">·</span> }
            @case ('archived') { <span class="archtag">{{ part.text }}</span> }
            @case ('typed') { <span class="typed">{{ part.text }}</span> }
            @default { <span>{{ part.text }}</span> }
          }
        }
      </p>
    </div>
    <span class="hent__who">
      <span class="sr-only">By </span>
      <span class="avatar avatar--sm" [class.avatar--sys]="v.who.kind === 'vitals'" [class.avatar--none]="v.who.kind === 'nobody'" aria-hidden="true">{{ v.who.initials }}</span>
      <span>
        @if (v.who.kind === 'nobody') {
          <span class="muted">{{ v.who.name }}</span>
        } @else {
          {{ v.who.name }}
        }
        @if (v.who.sub) {
          <small>{{ v.who.sub }}</small>
        }
      </span>
    </span>
    <span class="btn btn--icon btn--quiet hent__go" aria-hidden="true" (click)="toggled.emit()"><app-icon name="down" /></span>
    <div class="hent__det" [id]="id() + '-d'" [hidden]="!open()">
      @if (open()) {
        <app-save-detail [save]="v.save" [ctx]="ctx()" />
      }
    </div>
  `,
  styles: `
    :host {
      --row-bg: var(--c-raised);
      position: relative; display: grid; grid-template-columns: var(--tl-when) var(--tl-spine) minmax(0, 1fr) var(--tl-who) var(--control-h-sm);
      grid-template-areas: "when spine main who go" ". spine det det det"; column-gap: var(--s-3); padding: 0 var(--s-4); background: var(--row-bg);
      border-bottom: var(--line) solid var(--c-hairline);
    }
    :host(:last-child) { border-bottom: 0; }
    :host(:hover) { --row-bg: var(--c-row-hover); }
    :host(.is-open), :host(.is-open:hover) { --row-bg: var(--c-panel); }
    .hent__when { grid-area: when; padding: var(--s-3) 0; font: 400 var(--fs-mono-sm)/21px var(--f-mono); color: var(--c-steel); font-variant-numeric: tabular-nums; white-space: nowrap; }
    .hent__spine { grid-area: spine; position: relative; display: flex; justify-content: center; align-items: flex-start; padding-top: calc(var(--s-3) + (21px - var(--mk)) / 2); }
    .hent__spine::before { content: ""; position: absolute; left: 50%; top: 0; bottom: calc(-1 * var(--line)); margin-left: calc(var(--line) / -2); width: var(--line); background: var(--c-hairline-strong); }
    :host(:first-child) .hent__spine::before { top: calc(var(--s-3) + 10px); }
    :host(:last-child) .hent__spine::before { bottom: auto; height: calc(var(--s-3) + 10px); }
    :host(:only-child) .hent__spine::before { display: none; }
    .hent__spine app-mark { box-shadow: 0 0 0 var(--s-1) var(--row-bg); }
    .hent__main { grid-area: main; min-width: 0; padding: var(--s-3) 0; display: flex; flex-direction: column; gap: var(--s-0); }
    .hent__sum { align-self: flex-start; min-height: 24px; padding: 0; border: 0; background: none; text-align: left; color: var(--c-ink); font: 600 var(--fs-base)/1.4 var(--f-body); overflow-wrap: anywhere; }
    .hent__sum:hover { color: var(--c-link); text-decoration: underline; text-underline-offset: 2px; }
    .hent__sum .mono { font-size: var(--fs-mono); font-weight: 500; }
    .hent__meta { display: flex; flex-wrap: wrap; align-items: baseline; gap: var(--s-1) var(--s-2); font-size: var(--fs-sm); color: var(--c-steel); }
    .hent__meta .kind { font-size: var(--fs-2xs); }
    .hent__meta a { display: inline-flex; align-items: center; min-height: 24px; color: var(--c-ink); font-weight: 600; }
    .hent__meta a:hover { color: var(--c-link); }
    .sep { color: var(--c-hairline-strong); }
    .areatag, .archtag { display: inline-flex; align-items: center; padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-ink); font: 700 var(--fs-3xs)/1.7 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; white-space: nowrap; background: var(--c-panel); }
    .archtag { background-image: repeating-linear-gradient(-45deg, var(--c-hairline) 0 var(--line), transparent var(--line) var(--s-1)); }
    .typed { font: 500 var(--fs-mono)/1.3 var(--f-mono); padding: 0 var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-code-bg); color: var(--c-ink); }
    .hent__who { grid-area: who; display: flex; align-items: center; gap: var(--s-2); min-width: 0; padding: var(--s-3) 0; font-size: var(--fs-sm); line-height: 1.3; }
    .hent__who > span:last-child { min-width: 0; overflow-wrap: anywhere; }
    .hent__who small { display: block; font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); }
    .avatar--sm { width: var(--avatar-sm); height: var(--avatar-sm); font-size: var(--fs-2xs); flex: none; }
    .avatar--sys { background: var(--c-raised); color: var(--c-ink); border: var(--line) dashed var(--c-ink); }
    .avatar--none { background: transparent; color: var(--c-steel); border: var(--line) dashed var(--c-steel); }
    .hent__go { grid-area: go; align-self: start; margin-top: calc(var(--s-3) - var(--s-1)); color: var(--c-steel); cursor: pointer; }
    :host(.is-open) .hent__go { transform: rotate(180deg); }
    .hent__det { grid-area: det; min-width: 0; padding: 0 0 var(--s-4); }
    @media (max-width: 760px) {
      :host { grid-template-columns: var(--tl-spine) minmax(0, 1fr) var(--control-h-sm); grid-template-areas: "spine when go" "spine main go" "spine who who" "spine det det"; column-gap: var(--s-2); padding: 0 var(--s-3); }
      .hent__when { padding: var(--s-3) 0 0; line-height: 1.4; }
      .hent__main { padding: var(--s-1) 0 0; }
      .hent__who { padding: var(--s-1) 0 var(--s-3); font-size: var(--fs-xs); }
      .hent__who small { display: inline; margin-left: var(--s-1); }
    }
  `,
})
export class SaveEntry {
  readonly view = input.required<SaveView>();
  readonly ctx = input.required<SaveContext>();
  readonly open = input(false);

  /** Unique on the page: the entry's id, and its sentence's and detail's. */
  readonly id = input.required<string>();

  readonly toggled = output();
}
~~~~

Create `client/src/app/audit/save-facts.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CopyButton } from '../shared/copy-button';
import { Icon } from '../shared/icon';
import { MicrosoftMark } from '../shared/microsoft-mark';
import type { Fact } from './save-detail-model';

/**
 * A few facts in a small plate grid (the samples' `.facts`): sign-in activity (the method, the account, the browser's
 * address and its type, with the user agent it was worked out from), an export, a CSV download, the daily clean-up.
 */
@Component({
  selector: 'app-save-facts',
  imports: [CopyButton, Icon, MicrosoftMark, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dl class="facts">
      @for (fact of facts(); track fact.label) {
        <div [class.is-bad]="fact.bad" [class.span-2]="fact.span === 2" [class.span-3]="fact.span === 3">
          <dt class="label">{{ fact.label }}</dt>
          <dd>
            @if (fact.method === 'microsoft') {
              <span class="methodtag"><app-microsoft-mark size="xs" />Microsoft</span>
            } @else if (fact.method === 'password') {
              <span class="methodtag"><app-icon name="key" size="xs" />Password</span>
            } @else if (fact.link) {
              <a [routerLink]="fact.link">{{ text(fact) }}</a>
            } @else if (fact.typed) {
              <span class="typed">{{ text(fact) }}</span>
            } @else {
              @for (part of fact.value; track $index) {
                <span [class.mono]="part.mono">{{ part.text }}</span>
              }
            }
            @if (fact.copy) {
              <app-copy-button [value]="fact.copy" [label]="'the ' + fact.label.toLowerCase()" />
            }
            @if (fact.userAgent) {
              <small class="ua">{{ fact.userAgent }}</small>
            }
            @if (fact.small) {
              <small>{{ fact.small }}</small>
            }
          </dd>
        </div>
      }
    </dl>
  `,
  styles: `
    .facts { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--line); margin: 0; background: var(--c-hairline); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; }
    .facts > div { min-width: 0; padding: var(--s-2) var(--s-3); background: var(--c-raised); }
    dt { margin-bottom: var(--s-1); }
    dd { margin: 0; display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-1) var(--s-2); font-weight: 600; font-size: var(--fs-md); min-width: 0; overflow-wrap: anywhere; }
    dd .mono { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
    dd small { flex-basis: 100%; font-size: var(--fs-xs); color: var(--c-steel); font-weight: 400; }
    dd small.ua { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); }
    .span-2 { grid-column: span 2; }
    .span-3 { grid-column: 1 / -1; }
    .is-bad dd { color: var(--c-red); }
    .methodtag { display: inline-flex; align-items: center; gap: var(--s-1); color: var(--c-ink); }
    .typed { font: 500 var(--fs-mono)/1.3 var(--f-mono); padding: 0 var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-code-bg); }
    @media (max-width: 760px) { .facts { grid-template-columns: minmax(0, 1fr); } .span-2 { grid-column: auto; } }
  `,
})
export class SaveFacts {
  readonly facts = input.required<readonly Fact[]>();

  protected text(fact: Fact): string {
    return fact.value.map((p) => p.text).join('');
  }
}
~~~~

Create `client/src/app/audit/value-diff.ts`:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { prepareRichText } from '../fields/rich-text';
import { CopyButton } from '../shared/copy-button';
import { Icon } from '../shared/icon';
import { ToastService } from '../shared/toast.service';
import { textOfHtml } from './save-detail-model';
import { diffWords, markHtml } from './word-diff';

/**
 * Long text and rich text (the audit history spec, 3.1): one view with the words added and removed marked, and a switch
 * to show the old and new text in full, side by side, each with Copy. Rich text keeps its paragraphs, lists and links.
 */
@Component({
  selector: 'app-value-diff',
  imports: [CopyButton, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (full()) {
      <div class="rdiff__cols">
        <div class="rdiff__col rdiff__col--old">
          <header><span class="label">Before</span><app-copy-button [value]="beforeText()" [label]="label() + ' before'" /></header>
          @if (html()) {
            <div class="rdiff__body rte" [innerHTML]="beforeHtml()"></div>
          } @else {
            <div class="rdiff__body">{{ before() }}</div>
          }
        </div>
        <div class="rdiff__col">
          <header><span class="label">After</span><app-copy-button [value]="afterText()" [label]="label() + ' after'" /></header>
          @if (html()) {
            <div class="rdiff__body rte" [innerHTML]="afterHtml()"></div>
          } @else {
            <div class="rdiff__body">{{ after() }}</div>
          }
        </div>
      </div>
    } @else if (html()) {
      <div class="rdiff__body wd rte" [innerHTML]="marked()"></div>
    } @else {
      <!-- On one line: spaces between the pieces would read as spaces in the text. -->
      <div class="rdiff__body wd"><span>@for (piece of pieces(); track $index) {@switch (piece.kind) {@case ('del') {<del>{{ piece.text }}</del>}@case ('add') {<ins>{{ piece.text }}</ins>}@default {<span>{{ piece.text }}</span>}}}</span></div>
    }
    <div class="rdiff__bar">
      <button class="switch" type="button" role="switch" [attr.aria-checked]="full()" (click)="full.set(!full())"><span class="switch__track" aria-hidden="true"></span>Show old and new in full</button>
      @if (!full()) {
        <span class="dkey"><span><ins class="wd">Added</ins></span><span><del class="wd">Removed</del></span></span>
      }
      <span class="actions">
        <button class="btn btn--sm btn--quiet" type="button" (click)="copy(beforeText(), 'before')"><app-icon name="copy" size="xs" />Copy before</button>
        <button class="btn btn--sm btn--quiet" type="button" (click)="copy(afterText(), 'after')"><app-icon name="copy" size="xs" />Copy after</button>
      </span>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .rdiff__body { display: flex; flex-direction: column; gap: var(--s-2); max-width: var(--prose-w); font-size: var(--fs-base); line-height: 1.65; white-space: pre-line; }
    .rdiff__body.rte { white-space: normal; }
    .wd ins, ins.wd, .wd ::ng-deep ins { text-decoration: underline var(--line-2) var(--c-go); text-underline-offset: 3px; background: var(--c-go-soft); color: var(--c-ink); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .wd del, del.wd, .wd ::ng-deep del { text-decoration: line-through var(--line-2) var(--c-red); background: var(--c-red-soft); color: var(--c-ink); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .rdiff__bar { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-2) var(--s-4); padding-top: var(--s-2); border-top: var(--line) dashed var(--c-hairline-strong); }
    .rdiff__bar .switch { height: var(--control-h-sm); font-size: var(--fs-sm); }
    .rdiff__bar .actions { margin-left: auto; gap: var(--s-1); }
    .dkey { display: inline-flex; flex-wrap: wrap; gap: var(--s-2) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); }
    .rdiff__cols { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-3); }
    .rdiff__col { display: flex; flex-direction: column; gap: var(--s-2); min-width: 0; padding: var(--s-3); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); }
    .rdiff__col header { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); }
    .rdiff__col .rdiff__body { font-size: var(--fs-md); }
    .rdiff__col--old .rdiff__body { color: var(--c-steel); }
    @media (max-width: 760px) { .rdiff__cols { grid-template-columns: minmax(0, 1fr); } .rdiff__bar .actions { margin-left: 0; width: 100%; } }
    @media (forced-colors: active) { .wd ins, ins.wd, .wd del, del.wd { text-decoration-color: CanvasText; } }
  `,
})
export class ValueDiff {
  private readonly document = inject(DOCUMENT);
  private readonly toasts = inject(ToastService);

  readonly before = input.required<string>();
  readonly after = input.required<string>();

  /** Rich text (HTML, as the server sanitized it) rather than plain long text. */
  readonly html = input(false);

  /** The field's label, for the copy buttons' names. */
  readonly label = input('the text');

  protected readonly full = signal(false);
  protected readonly pieces = computed(() => diffWords(this.before(), this.after()));
  protected readonly beforeHtml = computed(() => prepareRichText(this.before(), this.document));
  protected readonly afterHtml = computed(() => prepareRichText(this.after(), this.document));

  /** Marked after each side is prepared, so the marks aren't taken for tags rich text doesn't allow. */
  protected readonly marked = computed(() => markHtml(this.beforeHtml(), this.afterHtml()));
  protected readonly beforeText = computed(() => (this.html() ? textOfHtml(this.before()) : this.before()));
  protected readonly afterText = computed(() => (this.html() ? textOfHtml(this.after()) : this.after()));

  protected async copy(text: string, side: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      this.toasts.show(`Copied ${this.label()} ${side}.`);
    } catch {
      this.toasts.show('Couldn’t copy. Select the text and copy it instead.');
    }
  }
}
~~~~

Create `client/src/app/history/history-filters.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { HistoryKind, HistoryPerson } from '../api/types';
import { MarkLamp } from '../audit/mark';
import { Icon, type IconName } from '../shared/icon';

/** What a history is filtered by, as its address says it: kinds (none is every kind), a person, and days. */
export interface HistoryFilters {
  readonly kinds: readonly HistoryKind[];
  /** A user name, or `vitals` for what VITALS did on its own. */
  readonly person: string | null;
  readonly from: string | null;
  readonly to: string | null;
}

/** A kind in the filter: its name, a few words under it, how many saves it has, and its icon. */
export interface KindRow {
  readonly kind: HistoryKind;
  readonly name: string;
  readonly sub: string | null;
  readonly count: number;
  readonly icon: IconName | null;
  /** For the record itself: its class, in a small block, as the plate shows it. */
  readonly cls?: string;
}

/** A quick range of days, from today back. */
export type QuickRange = 'all' | '7' | '30' | 'year';

/**
 * The History tab's filters (the audit history spec, 3.1; choice 2): what changed, a checkbox per kind with how many saves
 * it has; who; when, as a few quick ranges and two dates; and the key to the lamps. Every change goes up as new filters.
 */
@Component({
  selector: 'app-history-filters',
  imports: [Icon, MarkLamp],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let f = filters();
    <fieldset class="hgrp">
      <legend class="hgrp__k"><span class="label">What changed</span></legend>
      <div class="krows">
        @for (row of kinds(); track row.kind) {
          <label class="krow" [class.is-zero]="row.count === 0">
            <input type="checkbox" [checked]="checked(row.kind)" (change)="toggle(row.kind, $any($event.target).checked)" />
            <span class="krow__box" aria-hidden="true"><app-icon name="check" /></span>
            <span class="krow__ico" aria-hidden="true">
              @if (row.icon) {
                <app-icon [name]="row.icon" />
              } @else {
                <span class="cls">{{ row.cls }}</span>
              }
            </span>
            <span class="krow__name">{{ row.name }}@if (row.sub) {<small>{{ row.sub }}</small>}</span>
            <span class="krow__n"><span class="sr-only">, </span>{{ row.count.toLocaleString('en-US') }}<span class="sr-only"> {{ row.count === 1 ? 'save' : 'saves' }}</span></span>
          </label>
        }
      </div>
      <p class="hgrp__k">
        <button class="linkbtn" type="button" (click)="changed.emit({ kinds: [], person: f.person, from: f.from, to: f.to })">Every kind</button>
        <button class="linkbtn" type="button" (click)="changed.emit({ kinds: ['record'], person: f.person, from: f.from, to: f.to })">Only this {{ kind() }}</button>
      </p>
    </fieldset>
    <div class="hgrp">
      <label class="label" for="h-person">Who</label>
      <span class="select select--sm">
        <select id="h-person" [value]="f.person ?? ''" (change)="changed.emit({ kinds: f.kinds, person: $any($event.target).value || null, from: f.from, to: f.to })">
          <option value="">Anyone</option>
          @for (person of people(); track person.userId) {
            <option [value]="person.userName ?? 'vitals'" [selected]="(person.userName ?? 'vitals') === f.person">{{ person.name }}</option>
          }
        </select>
        <app-icon name="down" size="xs" />
      </span>
    </div>
    <fieldset class="hgrp">
      <legend class="label">When</legend>
      <div class="quick" role="group" aria-label="Quick ranges">
        @for (quick of ranges; track quick.range) {
          <button type="button" [attr.aria-pressed]="range() === quick.range" (click)="pick(quick.range)">{{ quick.label }}</button>
        }
      </div>
      <div class="hdates">
        <label>From<input class="input" type="date" [min]="min()" [max]="today()" [value]="f.from ?? ''" (change)="date('from', $any($event.target).value)" /></label>
        <label>To<input class="input" type="date" [min]="min()" [max]="today()" [value]="f.to ?? ''" (change)="date('to', $any($event.target).value)" /></label>
      </div>
    </fieldset>
    <ul class="mkkey" aria-label="What each mark means">
      <li><app-mark kind="create" />Added or created</li>
      <li><app-mark kind="update" />Changed</li>
      <li><app-mark kind="reveal" />Secret viewed</li>
      <li><app-mark kind="review" />Reviewed</li>
      <li><app-mark kind="archive" />Archived</li>
      <li><app-mark kind="export" />Exported</li>
    </ul>
  `,
  styles: `
    :host { display: flex; flex-direction: column; }
    .hgrp { display: flex; flex-direction: column; gap: var(--s-2); min-width: 0; margin: 0; padding: var(--s-3) var(--s-4) var(--s-4); border: 0; border-bottom: var(--line) solid var(--c-hairline); }
    .hgrp > legend { float: left; width: 100%; padding: 0; margin-bottom: var(--s-2); }
    .hgrp > legend + * { clear: both; }
    .hgrp__k { display: flex; align-items: baseline; justify-content: space-between; gap: var(--s-2); }
    .hgrp__k .linkbtn { font-size: var(--fs-xs); font-weight: 600; }
    .select, select { width: 100%; }
    .krows { display: flex; flex-direction: column; gap: var(--s-0); }
    .krow { position: relative; display: grid; grid-template-columns: auto auto minmax(0, 1fr) auto; gap: var(--s-2); align-items: center; min-height: var(--control-h-sm); padding: 0 var(--s-2); margin: 0 calc(-1 * var(--s-2)); border-radius: var(--r-1); cursor: pointer; font-size: var(--fs-md); }
    .krow input { position: absolute; inset: 0; width: 100%; height: 100%; margin: 0; opacity: 0; cursor: pointer; }
    .krow__box { display: grid; place-items: center; width: var(--icon-sm); height: var(--icon-sm); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: transparent; }
    .krow input:checked + .krow__box { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
    .krow input:focus-visible + .krow__box { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .krow__ico { color: var(--c-steel); display: inline-flex; }
    .krow__ico .cls { width: var(--icon-sm); height: var(--icon-sm); font-size: var(--fs-2xs); }
    .krow__n { font: 400 var(--fs-mono-sm)/1 var(--f-mono); color: var(--c-steel); font-variant-numeric: tabular-nums; }
    .krow:hover { background: var(--c-row-hover); }
    .krow:has(input:not(:checked)) .krow__name, .krow.is-zero .krow__name { color: var(--c-steel); }
    .krow small { display: block; font-size: var(--fs-2xs); color: var(--c-steel); line-height: 1.2; }
    .hdates { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-2); }
    .hdates label { display: flex; flex-direction: column; gap: var(--s-1); font-size: var(--fs-xs); color: var(--c-steel); min-width: 0; }
    .hdates .input { height: var(--control-h-sm); padding: 0 var(--s-2); font-size: var(--fs-sm); }
    .quick { display: flex; flex-wrap: wrap; gap: var(--s-1); }
    .quick button { height: calc(var(--control-h-sm) - var(--s-1)); padding: 0 var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); color: var(--c-ink); font-size: var(--fs-xs); font-weight: 600; }
    .quick button:hover { border-color: var(--c-ink); }
    .quick button[aria-pressed="true"] { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
    .mkkey { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); font-size: var(--fs-xs); color: var(--c-steel); }
    .mkkey li { display: flex; align-items: center; gap: var(--s-2); }
    @media (forced-colors: active) {
      .krow input:checked + .krow__box { forced-color-adjust: none; background: Highlight; border-color: Highlight; color: HighlightText; }
      .quick button[aria-pressed="true"] { outline: var(--line-2) solid Highlight; }
    }
  `,
})
export class HistoryFiltersPanel {
  readonly kinds = input.required<readonly KindRow[]>();
  readonly people = input.required<readonly HistoryPerson[]>();
  readonly filters = input.required<HistoryFilters>();
  /** "system" or "component", for "Only this system". */
  readonly kind = input.required<string>();
  /** Today, and the first day the history has, as the date fields' bounds. */
  readonly today = input.required<string>();
  readonly min = input<string | null>(null);

  readonly changed = output<HistoryFilters>();

  protected readonly ranges: readonly { range: QuickRange; label: string }[] = [
    { range: 'all', label: 'Any time' },
    { range: '7', label: '7 days' },
    { range: '30', label: '30 days' },
    { range: 'year', label: 'This year' },
  ];

  /** The quick range the dates are, if they are one. */
  readonly range = computed<QuickRange | null>(() => rangeOf(this.filters(), this.today()));

  protected checked(kind: HistoryKind): boolean {
    const kinds = this.filters().kinds;
    return kinds.length === 0 || kinds.includes(kind);
  }

  protected toggle(kind: HistoryKind, on: boolean): void {
    const all = this.kinds().map((k) => k.kind);
    const current = this.filters().kinds.length === 0 ? all : this.filters().kinds;
    const kinds = on ? [...current, kind] : current.filter((k) => k !== kind);
    const ordered = all.filter((k) => kinds.includes(k));
    this.changed.emit({ ...this.filters(), kinds: ordered.length === all.length ? [] : ordered });
  }

  protected pick(range: QuickRange): void {
    this.changed.emit({ ...this.filters(), ...rangeDays(range, this.today()) });
  }

  protected date(which: 'from' | 'to', value: string): void {
    this.changed.emit({ ...this.filters(), [which]: value || null });
  }
}

/** A local day ("2026-10-10") moved by some days. */
export function addDays(day: string, days: number): string {
  const [y, m, d] = day.split('-').map(Number);
  const date = new Date(y!, m! - 1, d! + days);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

/** The days of a quick range: the last 7 or 30 days with today, this year, or any time. */
export function rangeDays(range: QuickRange, today: string): { from: string | null; to: string | null } {
  switch (range) {
    case '7':
      return { from: addDays(today, -6), to: today };
    case '30':
      return { from: addDays(today, -29), to: today };
    case 'year':
      return { from: `${today.slice(0, 4)}-01-01`, to: today };
    default:
      return { from: null, to: null };
  }
}

/** Which quick range some dates are, if any. */
export function rangeOf(filters: { readonly from: string | null; readonly to: string | null }, today: string): QuickRange | null {
  for (const range of ['all', '7', '30', 'year'] as const) {
    const days = rangeDays(range, today);
    if (days.from === filters.from && days.to === filters.to) {
      return range;
    }
  }

  return null;
}
~~~~

Create `client/src/app/history/record-history.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, computed, inject, input, linkedSignal, resource, signal, Injector } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import type { AuditSave, HistoryKind, RecordHistory as History, RecordResponse } from '../api/types';
import { AuditService } from '../audit/audit.service';
import { SaveDays } from '../audit/save-days';
import { contextOf, formatDayOf, localDay, viewOf } from '../audit/save-view';
import { AdminIcon } from '../admin/admin-icon';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { loadFailure } from '../shared/problems';
import { HistoryFiltersPanel, type HistoryFilters, type KindRow, addDays, rangeOf } from './history-filters';
import { RecordViews } from './record-views';

/** How many saves a page brings. */
export const PAGE = 15;

const KIND_ORDER: readonly HistoryKind[] = ['record', 'components', 'knowledge', 'attachments', 'links', 'reviews', 'secrets', 'exports'];

/** The time zone the times are in, as people say it: "Central". */
export function zoneName(now: Date): string {
  const part = new Intl.DateTimeFormat('en-US', { timeZoneName: 'longGeneric' }).formatToParts(now).find((p) => p.type === 'timeZoneName');
  return (part?.value ?? 'local').replace(/ Time$/, '');
}

/**
 * A system's or component's History (the audit history spec, 3.1; choices 1, 2, 4, 13 and 14): under the plate, beside
 * the Record view. The filters (what changed, with counts; who; when) are kept in the address, so a filtered history can
 * be shared; the log is the saves by day, newest first, a page at a time with Show more; each save opens to its detail.
 */
@Component({
  selector: 'app-record-history',
  imports: [AdminIcon, HistoryFiltersPanel, Icon, RecordViews, SaveDays],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <app-record-views [kind]="r.kind" [recordId]="r.id" [name]="r.name" view="history" [count]="history()?.total ?? null" [note]="scope() + ', newest first'" />
    <div class="hist">
      <aside class="panel hside" [class.is-open]="showFilters()" aria-labelledby="hs-title">
        <div class="panel__head">
          <h2 class="panel__title" id="hs-title">Filters</h2>
          @if (filtered()) {
            <button class="linkbtn" type="button" (click)="apply(none)">Clear all</button>
          }
          <button class="btn btn--sm hside__toggle" type="button" [attr.aria-expanded]="showFilters()" aria-controls="hs-body" (click)="showFilters.set(!showFilters())">
            <app-icon name="filter" size="xs" /><span>{{ showFilters() ? 'Hide filters' : 'Show filters' }}{{ filterCount() ? ' · ' + filterCount() + ' on' : '' }}</span>
          </button>
        </div>
        <app-history-filters class="hside__body" id="hs-body" [kinds]="kindRows()" [people]="history()?.people ?? []" [filters]="filters()" [kind]="r.kind" [today]="today()" [min]="since()" (changed)="apply($event)" />
      </aside>

      <section class="reg tlog" aria-labelledby="tl-title">
        <div class="reg__strip" aria-hidden="true">
          <span>VITALS · History</span><span>{{ scope() }}</span>
          @if (history(); as h) {
            <span>{{ h.total.toLocaleString('en-US') }} {{ h.total === 1 ? 'save' : 'saves' }}{{ h.firstAt ? ' since ' + formatDay(h.firstAt) : '' }}</span>
          }
        </div>
        <div class="reg__status">
          <h2 class="sr-only" id="tl-title">History of {{ r.name }}</h2>
          <span class="tlog__pos" role="status" tabindex="-1">
            @if (history(); as h) {
              @if (filtered()) {
                @if (h.matching > shown().length) {
                  Showing <strong>{{ shown().length }}</strong> of {{ h.matching.toLocaleString('en-US') }} matching saves
                } @else {
                  <strong>{{ h.matching }}</strong> {{ h.matching === 1 ? 'save matches' : 'saves match' }}
                }
              } @else {
                Showing <strong>{{ shown().length }}</strong> of {{ h.total.toLocaleString('en-US') }} {{ h.total === 1 ? 'save' : 'saves' }}
              }
            } @else if (!failure()) {
              Loading the history…
            }
          </span>
          @if (filtered()) {
            <span class="tlog__chips">
              @for (chip of chips(); track chip.key) {
                <button class="fchip" type="button" [attr.aria-label]="'Remove the filter ' + chip.label + ': ' + chip.value" (click)="unchip(chip.key)">
                  <span>{{ chip.label + ': ' }}<b>{{ chip.value }}</b></span><app-icon name="x" size="xs" />
                </button>
              }
              <button class="linkbtn" type="button" (click)="apply(none)">Clear all</button>
            </span>
          }
          <span class="rpp">Times are your own ({{ zone }})</span>
        </div>

        @if (failure(); as failure) {
          <div class="regmsg" role="alert">
            <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
            <div class="regmsg__body">
              <h3>The history didn’t load</h3>
              <p>{{ failure }}</p>
              <div class="actions"><button class="btn" type="button" (click)="page.reload()"><app-icon name="retry" />Try again</button></div>
            </div>
          </div>
        } @else if (history(); as h) {
          @if (shown().length === 0) {
            <div class="regmsg">
              <span class="slot" aria-hidden="true"><app-icon name="filter" /></span>
              <div class="regmsg__body">
                <h3>Nothing matches these filters</h3>
                <p>{{ nothing() }}</p>
                <div class="actions">
                  @if (filters().person) {
                    <button class="btn" type="button" (click)="unchip('person')"><app-admin-icon name="users" />Anyone</button>
                  }
                  <button class="btn btn--primary" type="button" (click)="apply(none)">Clear all filters</button>
                </div>
              </div>
            </div>
          } @else {
            <app-save-days [views]="views()" [ctx]="ctx()" [open]="open()" prefix="h" (toggled)="toggle($event)" />
            @if (h.total === 1 && !filtered()) {
              <p class="firstonly"><span class="pempty__slot" aria-hidden="true">0</span><span>Nothing else has happened to {{ r.name }} yet. Every change from now on appears here: who made it, when, and what each field was before.</span></p>
            }
          }
          <div class="reg__foot">
            <span>{{ footnote() }}</span>
            @if (next()) {
              <button class="btn" type="button" [disabled]="loadingMore()" (click)="more()"><app-icon name="down" />Show more</button>
            }
          </div>
        }
      </section>
    </div>
  `,
  styles: `
    :host { display: block; }
    .hist { display: grid; grid-template-columns: var(--hist-side) minmax(0, 1fr); gap: var(--s-6); align-items: start; margin-top: var(--s-4); }
    .hside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); }
    .hside .panel__head { justify-content: space-between; padding: var(--s-2) var(--s-4); }
    .hside .panel__title { font-size: var(--fs-md); }
    .hside .panel__head .linkbtn { font-size: var(--fs-sm); }
    .hside__toggle { display: none; }
    .tlog .reg__status { gap: var(--s-2) var(--s-3); }
    .tlog__chips { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; }
    .tlog__chips .fchip b { font-weight: 600; }
    .tlog__pos { font-variant-numeric: tabular-nums; }
    .tlog .regmsg { padding: var(--s-7) var(--s-6); }
    .firstonly { display: flex; gap: var(--s-3); align-items: center; padding: var(--s-4); border-top: var(--line) dashed var(--c-hairline-strong); font-size: var(--fs-sm); color: var(--c-steel); }
    .firstonly .pempty__slot { width: var(--cls-md); height: var(--cls-md); font-size: var(--fs-md); }
    .tlog .reg__foot .btn { min-width: 0; }
    @media (max-width: 1100px) {
      .hist { grid-template-columns: minmax(0, 1fr); gap: var(--s-4); }
      .hside { position: static; }
      .hside__toggle { display: inline-flex; }
      .hside:not(.is-open) .hside__body { display: none; }
      .hside.is-open .hside__body { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); }
      .hside:not(.is-open) .panel__head { border-bottom: 0; border-radius: var(--r-2); }
    }
    @media (max-width: 760px) {
      .hside.is-open .hside__body { grid-template-columns: minmax(0, 1fr); }
      .tlog .regmsg { padding: var(--s-6) var(--s-4); }
    }
    @media (max-width: 520px) { .tlog .reg__foot { flex-direction: column; align-items: stretch; } .tlog .reg__foot .btn { width: 100%; } }
  `,
})
export class RecordHistory {
  private readonly audit = inject(AuditService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly now = inject(CLOCK);

  readonly record = input.required<RecordResponse>();

  protected readonly none: HistoryFilters = { kinds: [], person: null, from: null, to: null };
  protected readonly zone = zoneName(this.now());
  protected readonly formatDay = (moment: string) => formatDayOf(localDay(moment));
  protected readonly today = computed(() => localDay(this.now()));

  private readonly query = toSignal(this.route.queryParamMap, { requireSync: true });

  /** The filters, from the address. */
  protected readonly filters = computed<HistoryFilters>(() => {
    const q = this.query();
    const day = (value: string | null) => (value && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : null);
    return {
      kinds: (q.get('kind') ?? '').split(',').filter((k): k is HistoryKind => KIND_ORDER.includes(k as HistoryKind)),
      person: q.get('person') || null,
      from: day(q.get('from')),
      to: day(q.get('to')),
    };
  });

  protected readonly filtered = computed(() => {
    const f = this.filters();
    return f.kinds.length > 0 || !!f.person || !!f.from || !!f.to;
  });

  protected readonly filterCount = computed(() => {
    const f = this.filters();
    return (f.kinds.length > 0 ? 1 : 0) + (f.person ? 1 : 0) + (f.from || f.to ? 1 : 0);
  });

  protected readonly showFilters = signal(false);

  /** The first page for the record and its filters. */
  protected readonly page = resource({
    params: () => ({ id: this.record().id, filters: this.filters() }),
    loader: ({ params }) => this.audit.history(params.id, { ...this.request(params.filters), take: PAGE }),
  });

  protected readonly history = computed<History | null>(() => (this.page.hasValue() ? (this.page.value() ?? null) : null));
  protected readonly failure = computed(() => (this.page.error() ? loadFailure(this.page.error()) : null));

  /** Older pages, read with Show more; a new first page starts afresh. */
  private readonly older = linkedSignal<History | null, readonly History[]>({ source: () => this.history(), computation: () => [] });
  protected readonly loadingMore = signal(false);

  protected readonly saves = computed<readonly AuditSave[]>(() => [...(this.history()?.saves ?? []), ...this.older().flatMap((p) => p.saves)]);
  protected readonly next = computed(() => (this.older().at(-1) ?? this.history())?.next ?? null);
  protected readonly ctx = computed(() => {
    const pages = [this.history(), ...this.older()].filter((p): p is History => p !== null);
    return contextOf({ records: pages.flatMap((p) => p.records), accounts: pages.flatMap((p) => p.accounts) }, this.record().id);
  });

  protected readonly views = computed(() => this.saves().map((save) => viewOf(save, this.ctx())));
  protected readonly shown = this.saves;

  /** The saves opened; the newest is open when a history arrives. */
  protected readonly open = linkedSignal<readonly AuditSave[], ReadonlySet<string>>({
    source: () => this.history()?.saves ?? [],
    computation: (saves) => new Set(saves.slice(0, 1).map((save) => viewOf(save, this.ctx()).key)),
  });

  protected readonly scope = computed(() => `${this.record().name} and ${this.record().kind === 'system' ? 'everything under it' : 'what hangs off it'}`);
  protected readonly since = computed(() => (this.history()?.firstAt ? localDay(this.history()!.firstAt!) : null));

  protected readonly kindRows = computed<KindRow[]>(() => {
    const h = this.history();
    const record = this.record();
    const count = (kind: HistoryKind) => h?.kinds.find((k) => k.kind === kind)?.saves ?? 0;
    const system = record.kind === 'system';
    const archived = h?.archivedComponents ?? 0;
    const components = (h?.components ?? 0) - archived;
    return [
      { kind: 'record', name: system ? 'This system' : 'This component', sub: null, count: count('record'), icon: null, cls: record.classCode ?? '·' },
      { kind: 'components', name: system ? 'Components' : 'Its components', sub: archived > 0 ? `${components}, and ${archived} archived` : null, count: count('components'), icon: 'layers' },
      { kind: 'knowledge', name: 'Knowledge entries', sub: null, count: count('knowledge'), icon: 'book' },
      { kind: 'attachments', name: 'Attachments', sub: null, count: count('attachments'), icon: 'paper' },
      { kind: 'links', name: 'Links', sub: 'From it and to it', count: count('links'), icon: 'link' },
      { kind: 'reviews', name: 'Reviews', sub: null, count: count('reviews'), icon: 'check' },
      { kind: 'secrets', name: 'Secrets', sub: 'Set, cleared and viewed', count: count('secrets'), icon: 'key' },
      { kind: 'exports', name: 'Exports', sub: null, count: count('exports'), icon: 'export' },
    ];
  });

  /** The filters as removable chips. */
  protected readonly chips = computed(() => {
    const f = this.filters();
    const chips: { key: 'kinds' | 'person' | 'dates'; label: string; value: string }[] = [];
    if (f.kinds.length > 0) {
      chips.push({ key: 'kinds', label: 'What', value: f.kinds.map((k) => this.kindName(k)).join(', ') });
    }

    if (f.person) {
      chips.push({ key: 'person', label: 'Who', value: this.personName(f.person) });
    }

    if (f.from || f.to) {
      chips.push({ key: 'dates', label: 'When', value: this.rangeWords() });
    }

    return chips;
  });

  /** What the history says when nothing matches. */
  protected readonly nothing = computed(() => {
    const f = this.filters();
    const kinds = f.kinds.length > 0 ? `${f.kinds.map((k) => this.kindName(k)).join(' or ').toLowerCase()} ` : '';
    const person = f.person ? `by ${this.personName(f.person)} ` : '';
    const when = f.from || f.to ? this.rangeWords().toLowerCase() : 'at any time';
    const since = this.history()?.firstAt ? this.formatDay(this.history()!.firstAt!) : 'its start';
    return `No saves in ${this.record().name}’s history are ${kinds}${person}${when}. The history is complete back to ${since}, so the filters are the only thing hiding anything.`;
  });

  protected readonly footnote = computed(() => {
    const h = this.history();
    const since = h?.firstAt ? this.formatDay(h.firstAt) : '';
    if (this.filtered()) {
      return 'History is read-only. Copy any old value to put it back by hand.';
    }

    if (this.next()) {
      return `Older saves go back to ${since}.`;
    }

    return h?.total === 1 ? 'That’s everything since it was created.' : `That’s everything, back to ${since}.`;
  });

  /** New filters go in the address; the page reads them from there. */
  protected apply(filters: HistoryFilters): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        kind: filters.kinds.length > 0 ? filters.kinds.join(',') : null,
        person: filters.person,
        from: filters.from,
        to: filters.to,
      },
    });
  }

  protected unchip(key: 'kinds' | 'person' | 'dates'): void {
    const f = this.filters();
    this.apply(key === 'kinds' ? { ...f, kinds: [] } : key === 'person' ? { ...f, person: null } : { ...f, from: null, to: null });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.tlog__pos')?.focus(), { injector: this.injector });
  }

  protected toggle(key: string): void {
    const open = new Set(this.open());
    if (!open.delete(key)) {
      open.add(key);
    }

    this.open.set(open);
  }

  /** Show more: the next page of older saves, and the focus on the first of them. */
  protected async more(): Promise<void> {
    const before = this.next();
    if (!before || this.loadingMore()) {
      return;
    }

    this.loadingMore.set(true);
    try {
      const page = await this.audit.history(this.record().id, { ...this.request(this.filters()), take: PAGE, before });
      const first = page.saves[0];
      this.older.update((pages) => [...pages, page]);
      if (first) {
        const key = viewOf(first, this.ctx()).key.replace(/[^A-Za-z0-9]+/g, '-');
        afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`#h-${key}-s`)?.focus(), { injector: this.injector });
      }
    } finally {
      this.loadingMore.set(false);
    }
  }

  /** The API's parameters for some filters: days in the reader's time zone, VITALS by who. */
  private request(filters: HistoryFilters): Record<string, string | readonly string[] | null> {
    const start = (day: string | null) => (day ? new Date(`${day}T00:00:00`).toISOString() : null);
    return {
      kind: filters.kinds,
      userName: filters.person && filters.person !== 'vitals' ? filters.person : null,
      who: filters.person === 'vitals' ? 'automatic' : null,
      from: start(filters.from),
      to: filters.to ? start(addDays(filters.to, 1)) : null,
    };
  }

  private kindName(kind: HistoryKind): string {
    return this.kindRows().find((k) => k.kind === kind)?.name ?? kind;
  }

  private personName(person: string): string {
    return this.history()?.people.find((p) => (p.userName ?? 'vitals') === person)?.name ?? person;
  }

  /** "Last 7 days", "Sep 11 to Oct 10", "From Sep 11", "Until Oct 10". */
  private rangeWords(): string {
    const f = this.filters();
    const range = rangeOf(f, this.today());
    if (range === '7') {
      return 'Last 7 days';
    }

    if (range === '30') {
      return 'Last 30 days';
    }

    if (range === 'year') {
      return 'This year';
    }

    const short = (day: string) => formatDayOf(day).replace(`, ${this.today().slice(0, 4)}`, '');
    return f.from && f.to ? `${short(f.from)} to ${short(f.to)}` : f.from ? `From ${short(f.from)}` : f.to ? `Until ${short(f.to)}` : '';
  }
}
~~~~

Create `client/src/app/history/record-views.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * A record's two views under its plate (choice 1): Record, the page everyone knows, and History, with how many saves it
 * has once they are counted. The chosen view's lamp is lit, as the theme switch's is.
 */
@Component({
  selector: 'app-record-views',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav class="rview" [attr.aria-label]="'Views of ' + name()">
      <a [routerLink]="base()" [attr.aria-current]="view() === 'record' ? 'page' : null">Record</a>
      <a [routerLink]="history()" [attr.aria-current]="view() === 'history' ? 'page' : null">
        History
        @if (count() !== null) {
          <span class="count">{{ count()!.toLocaleString('en-US') }}</span>
        }
      </a>
      @if (note()) {
        <span class="rview__note">{{ note() }}</span>
      }
    </nav>
  `,
  styles: `
    .rview { display: flex; align-items: stretch; gap: var(--s-6); border-bottom: var(--line) solid var(--c-hairline-strong); overflow-x: auto; scrollbar-width: none; }
    a { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-2) 0 var(--s-3); color: var(--c-steel); text-decoration: none; white-space: nowrap; font: 700 var(--fs-lg)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    a::before { content: ""; width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    a:hover { color: var(--c-ink); }
    a[aria-current="page"] { color: var(--c-ink); box-shadow: inset 0 calc(-1 * var(--line-3)) 0 var(--c-ink); }
    a[aria-current="page"]::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .count { font-size: var(--fs-3xs); padding: var(--s-0) var(--s-1); min-width: 0; letter-spacing: 0; }
    .rview__note { margin-left: auto; align-self: center; font-size: var(--fs-sm); color: var(--c-steel); white-space: nowrap; }
    @media (max-width: 900px) { .rview { gap: var(--s-5); } .rview__note { display: none; } }
    @media (max-width: 520px) { .rview { gap: var(--s-4); } a { font-size: var(--fs-md); } }
    @media (forced-colors: active) { a[aria-current="page"] { outline: var(--line-2) solid Highlight; outline-offset: calc(-1 * var(--line-2)); } }
  `,
})
export class RecordViews {
  readonly kind = input.required<'system' | 'component'>();
  readonly recordId = input.required<string>();
  readonly name = input.required<string>();
  readonly view = input.required<'record' | 'history'>();

  /** How many saves the history has; null until it is known. */
  readonly count = input<number | null>(null);

  /** What the history covers, beside the views. */
  readonly note = input<string | null>(null);

  protected readonly base = computed(() => [this.kind() === 'system' ? '/systems' : '/components', this.recordId()]);
  protected readonly history = computed(() => [...this.base(), 'history']);
}
~~~~

In `client/src/app/records/record-page.html`, replace:

~~~~html

    <div class="record">
~~~~

with:

~~~~html

    @if (view() === 'history') {
      <!-- The history and the word marking load when History is first opened. -->
      @defer (on immediate) {
        <app-record-history [record]="r" />
      } @placeholder {
        <app-record-views [kind]="r.kind" [recordId]="r.id" [name]="r.name" view="history" />
      }
    } @else {
    <app-record-views [kind]="r.kind" [recordId]="r.id" [name]="r.name" view="record" />
    <div class="record">
~~~~

In `client/src/app/records/record-page.html`, replace:

~~~~html
      <app-on-call [record]="r" [system]="parentSystem()" [entries]="entryList()" [connect]="connect()" [needs]="needs()" [restore]="restore()" />
    </div>
  </section>
~~~~

with:

~~~~html
      <app-on-call [record]="r" [system]="parentSystem()" [entries]="entryList()" [connect]="connect()" [needs]="needs()" [restore]="restore()" />
    </div>
    }
  </section>
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
import { RecordSection } from './record-section';
import { RecordsService } from './records.service';
~~~~

with:

~~~~ts
import { RecordSection } from './record-section';
import { RecordHistory } from '../history/record-history';
import { RecordViews } from '../history/record-views';
import { RecordsService } from './records.service';
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
    OnCall,
    RecordPlate,
    RecordRemindersSection,
    RecordSection,
~~~~

with:

~~~~ts
    OnCall,
    RecordHistory,
    RecordPlate,
    RecordRemindersSection,
    RecordViews,
    RecordSection,
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
  readonly kind = input.required<RecordKind>();

~~~~

with:

~~~~ts
  readonly kind = input.required<RecordKind>();

  /** Which view under the plate: the record, or its history (sub-project 7, choice 1). */
  readonly view = input<'record' | 'history'>('record');

~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
      if (record) {
        this.title.setTitle(`${record.name}${record.kind === 'component' ? ` · ${record.systemName}` : ''} · VITALS`);
      }
~~~~

with:

~~~~ts
      if (record) {
        this.title.setTitle(`${this.view() === 'history' ? 'History · ' : ''}${record.name}${record.kind === 'component' ? ` · ${record.systemName}` : ''} · VITALS`);
      }
~~~~

In `client/src/styles/tokens.css`, replace:

~~~~css
  --col-state: 220px;
}

~~~~

with:

~~~~css
  --col-state: 220px;
}

/* Sub-project 7 sizes, from the audit history samples: the History tab's filters, a save on the spine (its time, the
   spine, who), the ledger's field and arrow columns, the lamps, the small avatar, Settings' keep bars and the facts. */
:root {
  --hist-side: 272px;
  --tl-when: 48px;
  --tl-spine: 16px;
  --tl-who: 176px;
  --led-field: 220px;
  --led-arrow: 28px;
  --mk: 10px;
  --avatar-sm: 24px;
  --keep-k: 128px;
  --keep-v: 188px;
  --keep-h: 12px;
  --fact-k: 120px;
  --q-min: 260px;
}

@media (max-width: 1280px) {
  :root {
    --hist-side: 248px;
    --tl-who: 156px;
    --led-field: 196px;
  }
}

~~~~

- [ ] **Step 4: Run the tests, lint and build**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error")
(cd client && npm run build 2>&1 | grep -E "Initial total|WARNING|ERROR|record-history" | sed -E "s/ +\| +[0-9.]+ kB *$//; s/^chunk-[A-Za-z0-9_-]+/chunk-(hash)/")
~~~~

Expected:

~~~~text
      Tests  1107 passed (1107)
All files pass linting.
                    | Initial total          | 536.95 kB
chunk-(hash).js   | record-history         | 111.23 kB
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

Run:

~~~~bash
git add client/src/app/app.routes.ts client/src/app/audit/ledger.ts client/src/app/audit/mark.ts client/src/app/audit/rows-diff.ts client/src/app/audit/save-days.ts
git add client/src/app/audit/save-detail.ts client/src/app/audit/save-entry.ts client/src/app/audit/save-facts.ts client/src/app/audit/value-diff.ts client/src/app/history/history-filters.ts
git add client/src/app/history/record-history.spec.ts client/src/app/history/record-history.ts client/src/app/history/record-views.ts client/src/app/records/record-page.html client/src/app/records/record-page.spec.ts
git add client/src/app/records/record-page.ts client/src/app/records/testing.ts client/src/styles/tokens.css
git commit -q -F - <<'EOF'
feat(client): the History view under a record's plate

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Next

Plan 3, `2026-10-10-audit-history-3-audit-log-and-admin.md`: the Audit log page, the overview's row, Keep sign-in activity for in Settings, See all and Sign-in activity, the end-to-end tests and the documents.
