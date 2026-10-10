import { ACCOUNTS, NOW, account, at, danaDetail } from './testing';
import { createdWords, firstName, linkEventWords, microsoftLead, microsoftWords, passwordWords, recordsWords, roleOf, roleText, rolesFor, seenWords, signsInWith, statusWords, suggestionWords } from './users-words';

describe('the accounts’ words', () => {
  it('says a role and what it includes, and saves it with the roles below it', () => {
    expect(roleOf(account())).toBe('Editor');
    expect([roleText('Administrator'), roleText('Editor'), roleText('Reader'), roleText(null)]).toEqual(['Administrator, also Editor and Reader', 'Editor, also Reader', 'Reader', 'No role']);
    expect([rolesFor('Reader'), rolesFor('Editor'), rolesFor('Administrator')]).toEqual([['Reader'], ['Reader', 'Editor'], ['Reader', 'Editor', 'Administrator']]);
    expect(firstName('Tomás Reyes')).toBe('Tomás');
  });

  it('says the last sign-in as the register does', () => {
    expect(seenWords(account({ lastSignInAt: at(10, 3, 8, 12) }), NOW)).toEqual({ main: 'Today, 08:12', sub: 'Oct 3, 2026' });
    expect(seenWords(account({ lastSignInAt: at(10, 2, 16, 38) }), NOW)).toEqual({ main: 'Yesterday, 16:38', sub: 'Oct 2, 2026' });
    expect(seenWords(account({ lastSignInAt: at(9, 24, 12, 0) }), NOW)).toEqual({ main: 'Sep 24, 2026', sub: '9 days ago' });
    expect(seenWords(ACCOUNTS[2]!, NOW)).toEqual({ main: 'Never', sub: 'Created Oct 1, 2026' });
  });

  it('says whether an account is active, locked out or deactivated, and since when', () => {
    expect(statusWords(account(), 'u-marcus', NOW)).toEqual({ kind: 'active', sub: '' });
    expect(statusWords(ACCOUNTS[5]!, 'u-marcus', NOW)).toEqual({ kind: 'locked', sub: 'Until 14:47, after 5 wrong passwords' });
    expect(statusWords(ACCOUNTS[0]!, 'u-marcus', NOW)).toEqual({ kind: 'off', sub: 'Aug 14 by you' });
    expect(statusWords(ACCOUNTS[0]!, 'u-sam', NOW)).toEqual({ kind: 'off', sub: 'Aug 14 by Marcus Lee' });
  });

  it('says where a suggested address comes from', () => {
    const fleetwise = { id: 'r-1', kind: 'system' as const, name: 'Fleetwise Maintenance', systemName: 'Fleetwise Maintenance', role: 'owner' as const };
    expect(suggestionWords({ email: 'rob.tanaka@riverton.example', records: [fleetwise] }, 'Rob Tanaka')).toEqual({ lead: 'Fleetwise Maintenance lists ', email: 'rob.tanaka@riverton.example', tail: ' for its owner, Rob Tanaka' });
    expect(suggestionWords({ email: 'rob.tanaka@riverton.example', records: [fleetwise, { ...fleetwise, id: 'r-2', name: 'Motor Pool', role: 'internal' }] }, 'Rob Tanaka')?.lead).toBe('Fleetwise Maintenance and 1 more record list ');
    expect(suggestionWords({ email: null, records: [] }, 'Rob Tanaka')).toBeNull();
  });
});

describe('an account page’s words', () => {
  it('says which records have the email, by role', () => {
    expect(recordsWords(danaDetail().records)).toBe('Owner of Harbor HR · internal contact on 2 of Harbor HR’s components');
    expect(recordsWords([{ id: 'r-1', kind: 'system', name: 'Harbor HR', systemId: 'r-1', systemName: 'Harbor HR', roles: ['internal'] }, { id: 'r-2', kind: 'system', name: 'Permit Portal', systemId: 'r-2', systemName: 'Permit Portal', roles: ['internal'] }])).toBe('Internal contact on Harbor HR and Permit Portal');
    expect(recordsWords([{ id: 'r-3', kind: 'component', name: 'Payroll export feed', systemId: 'r-1', systemName: 'Harbor HR', roles: ['owner'] }])).toBe('Owner on Payroll export feed');
    expect(recordsWords([])).toBeNull();
  });

  it('says how the password came to be, and when the account was created', () => {
    expect(passwordWords(danaDetail(), 'u-marcus')).toBe('Reset Mar 9, 2026 by you');
    expect(passwordWords(danaDetail({ password: { event: 'changed', at: at(6, 3), byId: 'u-dana', byName: 'Dana Whitfield' } }), 'u-marcus')).toBe('Changed by Dana, Jun 3, 2026');
    expect(passwordWords(danaDetail({ password: { event: 'changed', at: at(6, 3), byId: 'u-dana', byName: 'Dana Whitfield' } }), 'u-dana')).toBe('Changed by you, Jun 3, 2026');
    expect(passwordWords(danaDetail({ password: { event: 'created', at: null, byId: null, byName: null } }), 'u-marcus')).toBe('Set when the account was created');
    expect(createdWords({ at: at(1, 14, 9, 0, 2025), byId: 'u-marcus', byName: 'Marcus Lee' }, 'u-marcus')).toBe('Jan 14, 2025 by you');
    expect(createdWords({ at: at(1, 14, 9, 0, 2025), byId: null, byName: 'System' }, 'u-marcus')).toBe('Jan 14, 2025, when VITALS was installed');
    expect(createdWords(null, 'u-marcus')).toBe('Before VITALS kept a history');
  });
});

describe('the Microsoft link’s words', () => {
  const link = { email: 'dana.whitfield@riverton.example', objectId: '8c1f0e5a-3d27-4b91-a6e4-0f2c7d9b51e8', linkedAt: at(9, 14, 9, 2) };
  const microsoft = (mode: 'local' | 'hybrid' | 'sso' = 'hybrid') => ({ mode, tenantName: 'Riverton County', lastSignInAt: null, history: [] });

  it('says how someone last signed in, once VITALS knows', () => {
    expect(seenWords(account({ lastSignInAt: at(10, 2, 16, 38), lastSignInWith: 'microsoft' }), NOW)).toEqual({ main: 'Yesterday, 16:38', sub: 'With Microsoft' });
    expect(seenWords(account({ lastSignInAt: at(9, 24, 12, 0), lastSignInWith: 'password' }), NOW)).toEqual({ main: 'Sep 24, 2026', sub: 'With a password' });
  });

  it('says each account’s link in the Users list', () => {
    expect(microsoftWords(account({ microsoft: link }), 'u-marcus', NOW)).toEqual({ kind: 'on', label: 'Linked', sub: 'Since Sep 14' });
    expect(microsoftWords(ACCOUNTS[4]!, 'u-marcus', NOW)).toEqual({ kind: 'no', label: 'Can’t link', sub: 'No email to match' });
    expect(microsoftWords(ACCOUNTS[0]!, 'u-marcus', NOW)).toEqual({ kind: 'off', label: 'Not linked', sub: 'Deactivated' });
    expect(microsoftWords(account({ unlinked: { at: at(10, 3, 14, 36), byId: 'u-marcus', byName: 'Marcus Lee' } }), 'u-marcus', NOW)).toEqual({ kind: 'off', label: 'Not linked', sub: 'Unlinked today by you' });
    expect(microsoftWords(account(), 'u-marcus', NOW)).toEqual({ kind: 'off', label: 'Not linked', sub: 'Links at first sign-in' });
  });

  it('says how each person signs in, by mode', () => {
    const linked = danaDetail({ user: account({ microsoft: link }), microsoft: microsoft('sso') });
    const admin = danaDetail({ user: ACCOUNTS[3]!, microsoft: microsoft('sso') });
    const rob = danaDetail({ user: ACCOUNTS[4]!, microsoft: microsoft('sso') });

    expect(signsInWith(danaDetail({ microsoft: microsoft('local') }))).toBe('A password only');
    expect(signsInWith(danaDetail({ microsoft: microsoft('hybrid') }))).toBe('Microsoft or a password');
    expect(signsInWith(danaDetail({ user: ACCOUNTS[4]!, microsoft: microsoft('hybrid') }))).toBe('A password only');
    expect(signsInWith(linked)).toBe('Microsoft');
    expect(signsInWith(admin)).toBe('Microsoft, or a password from the small link');
    expect(signsInWith(rob)).toBe('Nothing, until the account has an email');
  });

  it('says what the account page’s lead says, and each entry of the link history', () => {
    const dana = danaDetail({ user: account({ microsoft: link }), microsoft: microsoft() });
    const unlinked = danaDetail({ user: account({ unlinked: { at: at(10, 3, 14, 36), byId: 'u-marcus', byName: 'Marcus Lee' } }), microsoft: microsoft() });
    const lead = (detail: ReturnType<typeof danaDetail>) => {
      const words = microsoftLead(detail, 'u-marcus', NOW);
      return `${words.main}${words.email ?? ''}${words.tail} / ${words.small}`;
    };

    expect(lead(dana)).toBe('Linked to Microsoft as dana.whitfield@riverton.example on Sep 14, 2026. / Later sign-ins match on the link, not the email, so a changed email doesn’t break it.');
    expect(lead(unlinked)).toBe('Not linked. Unlinked today at 14:36 by you. / Dana links again at the next Microsoft sign-in, to the Microsoft account whose email is dana.whitfield@riverton.example.');
    expect(lead(danaDetail({ user: ACCOUNTS[4]!, microsoft: microsoft('sso') }))).toBe('Not linked, and can’t be yet. / Sign-in is SSO only, so Rob can’t sign in with Microsoft until the account has an email.');

    const base = { at: at(9, 14, 9, 2), byId: 'u-dana', byName: 'Dana Whitfield', email: link.email, objectId: link.objectId, reason: null, linkedObjectId: null };
    expect(linkEventWords({ ...base, kind: 'linked' }, dana.user, 'u-marcus')).toEqual({ kind: 'link', label: 'Linked', what: 'At Dana’s first Microsoft sign-in, matched by email', about: 'dana.whitfield@riverton.example · object ID 8c1f0e5a…' });
    expect(linkEventWords({ ...base, kind: 'linked' }, dana.user, 'u-dana').what).toBe('At your first Microsoft sign-in, matched by email');
    expect(linkEventWords({ ...base, kind: 'unlinked', byId: 'u-marcus', byName: 'Marcus Lee' }, dana.user, 'u-marcus').what).toBe('By you. Dana links again at the next Microsoft sign-in.');
    expect(linkEventWords({ ...base, kind: 'refused', byId: null, byName: 'Microsoft sign-in', reason: 'deactivated' }, dana.user, 'u-marcus').what).toBe('Microsoft signed in as Dana, and VITALS refused: the account is deactivated.');
    expect(linkEventWords({ ...base, kind: 'refused', byId: null, byName: 'Microsoft sign-in', reason: 'notInGroup' }, dana.user, 'u-marcus').what).toBe('Dana’s Microsoft account isn’t in an allowed group.');
    expect(linkEventWords({ ...base, kind: 'refused', byId: null, byName: 'Microsoft sign-in', reason: 'tooManyGroups' }, dana.user, 'u-marcus').what).toBe('Dana’s Microsoft account is in too many groups for VITALS to check.');
  });
});
