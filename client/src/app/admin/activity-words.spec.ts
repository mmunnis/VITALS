import { activityDays, activityRow, zoneWords } from './activity-words';
import { NOW, at, danaActivity } from './testing';

describe('Recent activity’s words', () => {
  it('says each change as the sample does: what, the kind, what it was about and where', () => {
    const [changed, revealed, created, exported, added, reviewed] = danaActivity().map(activityRow);

    expect(changed).toMatchObject({ event: 'Changed', tone: 'update', kind: 'System', subject: 'Harbor HR', link: ['/systems', 'r-harbor'], path: null, note: 'Identity and Long description' });
    expect(revealed).toMatchObject({ event: 'Viewed a secret', tone: 'reveal', kind: 'Component', subject: 'svc_harbor_sftp', link: ['/components', 'r-feed'], path: 'on Harbor HR › Payroll export feed' });
    expect(created).toMatchObject({ event: 'Created', tone: 'create', kind: 'Knowledge entry', link: ['/knowledge', 'kb-47'], path: 'on Harbor HR › Payroll export feed' });
    expect(exported).toMatchObject({ event: 'Exported', tone: 'export', note: 'PDF' });
    expect(added).toMatchObject({ event: 'Added', kind: 'Attachment', subject: 'harbor-sso-flow.png', path: 'on Harbor HR' });
    expect(reviewed).toMatchObject({ event: 'Marked reviewed', tone: 'review', kind: 'Component', subject: 'Payroll export feed', path: 'on Harbor HR' });
  });

  it('links an account, a setting and a lookup list to their pages', () => {
    const base = { at: at(10, 3, 8, 20), record: null, detail: null };

    expect(activityRow({ ...base, action: 'create', entityType: 'User', subject: 'Grace Liu', subjectKey: 'gliu' })).toMatchObject({ event: 'Created', kind: 'Account', link: ['/admin/users', 'gliu'] });
    expect(activityRow({ ...base, action: 'passwordReset', entityType: 'User', subject: 'Tomás Reyes', subjectKey: 'treyes' })).toMatchObject({ event: 'Reset password', tone: 'update' });
    expect(activityRow({ ...base, action: 'update', entityType: 'Setting', subject: 'Organization name', subjectKey: 'OrganizationName' })).toMatchObject({ kind: 'Settings', link: ['/admin/settings'] });
    expect(activityRow({ ...base, action: 'update', entityType: 'Setting', subject: 'Reminder settings', subjectKey: 'Reminders' })).toMatchObject({ kind: 'Reminder settings', link: ['/admin/reminders'] });
    expect(activityRow({ ...base, action: 'update', entityType: 'LookupValue', subject: 'System classes', subjectKey: 'SystemClass' })).toMatchObject({ kind: 'Lookups', link: ['/admin/lookups', 'system-classes'] });
    expect(activityRow({ ...base, action: 'create', entityType: 'Template', subject: 'Vended System', subjectKey: 't-1' })).toMatchObject({ kind: 'Template', link: ['/admin/templates', 't-1'] });
    expect(activityRow({ ...base, action: 'publish', entityType: 'Template', subject: 'Vended System', subjectKey: 't-1', detail: 'Version 4' })).toMatchObject({ event: 'Published', tone: 'create', subject: 'Vended System', note: 'Version 4' });
    expect(activityRow({ ...base, action: 'delete', entityType: 'TemplateDraft', subject: 'Vended System', subjectKey: 't-1' })).toMatchObject({ event: 'Discarded the draft', kind: 'Template', link: ['/admin/templates', 't-1'] });
  });

  it('says linking, unlinking and break-glass sign-ins, and links the Sign-in settings', () => {
    const base = { at: at(10, 3, 8, 20), record: null };

    expect(activityRow({ ...base, action: 'link', entityType: 'User', subject: 'Dana Whitfield', subjectKey: 'dwhitfield', detail: 'dana.whitfield@riverton.example' })).toMatchObject({ event: 'Linked to Microsoft', tone: 'create', kind: 'Account', link: ['/admin/users', 'dwhitfield'], note: 'dana.whitfield@riverton.example' });
    expect(activityRow({ ...base, action: 'unlink', entityType: 'User', subject: 'Dana Whitfield', subjectKey: 'dwhitfield', detail: 'dana.whitfield@riverton.example' })).toMatchObject({ event: 'Unlinked from Microsoft', tone: 'update' });
    expect(activityRow({ ...base, action: 'signIn', entityType: 'User', subject: 'Marcus Lee', subjectKey: 'mlee', detail: null })).toMatchObject({ event: 'Signed in with a password', tone: 'reveal' });
    expect(activityRow({ ...base, action: 'update', entityType: 'Setting', subject: 'Sign-in settings', subjectKey: 'SignIn', detail: null })).toMatchObject({ kind: 'Sign-in settings', link: ['/admin/sign-in'] });
  });

  it('puts the changes under the reader’s days', () => {
    const days = activityDays([{ ...danaActivity()[0]!, at: at(10, 3, 8, 20) }, ...danaActivity()], NOW);

    expect(days.map((d) => [d.heading, d.rows.length])).toEqual([
      ['Today', 1],
      ['Yesterday', 4],
      ['Thursday, October 1', 1],
      ['Monday, September 14', 1],
    ]);
    expect(days[1]!.rows[0]!.time).toBe('16:05');
    expect(zoneWords()).not.toMatch(/ Time$/);
  });
});
