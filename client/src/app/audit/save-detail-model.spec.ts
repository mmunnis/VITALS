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
