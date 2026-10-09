import { ACCOUNTS, NOW, account, at } from './testing';
import { firstName, roleOf, roleText, rolesFor, seenWords, statusWords, suggestionWords } from './users-words';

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
