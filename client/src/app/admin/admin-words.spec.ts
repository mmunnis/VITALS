import { changeLine, count, dayWords, highestRole, initials, ladder, listed, nextRunWords, timeOf, who, withArticle } from './admin-words';

/** Saturday, October 3, 2026, mid-afternoon wherever the tests run. */
const NOW = new Date(2026, 9, 3, 14, 32);

describe('the admin screens’ words', () => {
  it('says days as the admin screens do: today, yesterday, this year without the year, before with it', () => {
    expect(dayWords(new Date(2026, 9, 3, 7, 0), NOW)).toBe('today');
    expect(dayWords(new Date(2026, 9, 2, 23, 59), NOW)).toBe('yesterday');
    expect(dayWords(new Date(2026, 8, 28, 10, 14), NOW)).toBe('Sep 28');
    expect(dayWords(new Date(2025, 0, 14, 9, 0), NOW)).toBe('Jan 14, 2025');
    expect(timeOf(new Date(2026, 9, 3, 7, 5))).toBe('07:05');
  });

  it('says who changed something: you, someone else, or VITALS itself', () => {
    expect(who({ byId: 'u-1', byName: 'Marcus Lee' }, 'u-1')).toBe('you');
    expect(who({ byId: 'u-2', byName: 'Sam Whitaker' }, 'u-1')).toBe('Sam Whitaker');
    expect(who({ byId: null, byName: 'System' }, 'u-1')).toBe('VITALS');
  });

  it('says an admin page’s last change', () => {
    const at = new Date(2026, 9, 1, 9, 3).toISOString();
    expect(changeLine({ at, byId: 'u-1', byName: 'Marcus Lee', what: 'Grace Liu’s account was created' }, 'u-1', NOW)).toBe('Last change Oct 1 by you: Grace Liu’s account was created');
    expect(changeLine({ at: new Date(2026, 9, 3, 8, 20).toISOString(), byId: 'u-2', byName: 'Sam Whitaker', what: 'System classes' }, 'u-1', NOW)).toBe('Last change today at 08:20 by Sam Whitaker: System classes');
    expect(changeLine(null, 'u-1', NOW)).toBe('No changes yet');
  });

  it('says when the next reminders go', () => {
    expect(nextRunWords(new Date(2026, 9, 3, 18, 0).toISOString(), NOW)).toBe('Today 18:00');
    expect(nextRunWords(new Date(2026, 9, 4, 7, 0).toISOString(), NOW)).toBe('Tomorrow 07:00');
    expect(nextRunWords(new Date(2026, 9, 6, 7, 0).toISOString(), NOW)).toBe('Oct 6, 07:00');
  });

  it('draws the role ladder up to the role, each role including the ones before it', () => {
    expect(highestRole(['Reader', 'Editor'])).toBe('Editor');
    expect(highestRole([])).toBeNull();
    expect(ladder('Editor').map((cell) => `${cell.letter}${cell.on ? '+' : '-'}`)).toEqual(['R+', 'E+', 'A-']);
    expect(ladder(null).filter((cell) => cell.on)).toEqual([]);
    expect([withArticle('Reader'), withArticle('Editor'), withArticle('Administrator')]).toEqual(['a Reader', 'an Editor', 'an Administrator']);
  });

  it('counts, lists and makes initials', () => {
    expect([count(1, 'account'), count(1200, 'account')]).toEqual(['1 account', '1,200 accounts']);
    expect([listed(['A']), listed(['A', 'B']), listed(['A', 'B', 'C'])]).toEqual(['A', 'A and B', 'A, B and C']);
    expect([initials('Marcus Lee'), initials('  tomás  reyes ')]).toEqual(['ML', 'TR']);
  });
});
