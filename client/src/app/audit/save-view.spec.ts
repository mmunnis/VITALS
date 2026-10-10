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
