import { LOOKUP_LISTS, type LookupRow, cycleImpact, lookupChanges, rowsOf, savedWords, useWords } from './lookups-words';

const classes = LOOKUP_LISTS[1]!;
const links = LOOKUP_LISTS[3]!;
const environments = LOOKUP_LISTS[2]!;

function row(overrides: Partial<LookupRow> & Pick<LookupRow, 'code'>): LookupRow {
  return { key: 0, label: overrides.code, days: '', inverse: '', active: true, isNew: false, moved: false, ...overrides };
}

describe('lookups words', () => {
  it('turns the saved values into rows in their order, with days as typed', () => {
    const rows = rowsOf([
      { code: 'B', label: 'B', sortOrder: 20, isActive: true, reviewCycleDays: 180, inverseLabel: null },
      { code: 'A', label: 'A', sortOrder: 10, isActive: false, reviewCycleDays: null, inverseLabel: null },
    ]);

    expect(rows.map((r) => [r.key, r.code, r.days, r.active])).toEqual([
      [0, 'A', '', false],
      [1, 'B', '180', true],
    ]);
  });

  it('says when a list was last saved, and by whom', () => {
    const now = new Date(2026, 9, 3, 14, 32);

    expect(savedWords({ at: new Date(2026, 8, 28, 10, 14).toISOString(), byId: 'u-sam', byName: 'Sam Whitaker' }, 'u-marcus', now)).toBe('Saved Sep 28 at 10:14 by Sam Whitaker');
    expect(savedWords({ at: new Date(2026, 9, 3, 9, 12).toISOString(), byId: 'u-marcus', byName: 'Marcus Lee' }, 'u-marcus', now)).toBe('Saved today at 09:12 by you');
    expect(savedWords({ at: new Date(2025, 0, 14, 9).toISOString(), byId: null, byName: 'System' }, 'u-marcus', now)).toBe('Saved Jan 14, 2025, when VITALS was installed');
    expect(savedWords(null, 'u-marcus', now)).toBe('');
  });

  it('says how a value is used', () => {
    expect(useWords({ code: 'B', uses: 4, records: 4 }, classes)).toBe('4 systems');
    expect(useWords({ code: 'Production', uses: 14, records: 7 }, environments)).toBe('14 servers on 7 records');
    expect(useWords({ code: 'replaced-by', uses: 1, records: 2 }, links)).toBe('1 link');
    expect(useWords({ code: 'D', uses: 0, records: 0 }, classes)).toBeNull();
    expect(useWords(undefined, classes)).toBeNull();
  });

  it('says what a shorter cycle does to the class’s reviews', () => {
    const reviews = [
      { systemId: 's1', name: 'GIS Map Services', classCode: 'B', basedOn: '2026-08-11', nextReviewDue: '2027-02-07' },
      { systemId: 's2', name: '311 Request Hub', classCode: 'B', basedOn: '2026-06-02', nextReviewDue: '2026-11-29' },
      { systemId: 's3', name: 'Grants Tracker', classCode: 'B', basedOn: '2026-05-14', nextReviewDue: '2026-11-10' },
      { systemId: 's4', name: 'Harbor HR', classCode: 'A', basedOn: '2026-01-01', nextReviewDue: '2026-04-01' },
    ];

    expect(cycleImpact('B', '120', 180, reviews, '2026-10-03')).toEqual({
      moves: 'Moves the next review of 3 class B systems 60 days earlier.',
      overdue: '2 become overdue:',
      overdueNames: '311 Request Hub and Grants Tracker.',
      back: null,
      backVerb: 'stop being overdue.',
    });
    expect(cycleImpact('A', '365', 90, reviews, '2026-10-03')).toEqual({
      moves: 'Moves the next review of 1 class A system 275 days later.',
      overdue: null,
      overdueNames: null,
      back: 'Harbor HR',
      backVerb: 'stops being overdue.',
    });
    expect(cycleImpact('D', '30', 365, reviews, '2026-10-03')?.moves).toBe('No systems are class D, so no review dates move.');
    expect(cycleImpact('B', '180', 180, reviews, '2026-10-03')).toBeNull();
    expect(cycleImpact('B', '', 180, reviews, '2026-10-03')).toBeNull();
  });

  it('lists what differs from what is saved', () => {
    const saved = [row({ code: 'A', days: '90' }), row({ code: 'B', days: '180' }), row({ code: 'C', days: '365' })];
    const rows = [row({ code: 'B', days: '120', moved: true }), row({ code: 'A', label: 'Alpha', days: '90', active: false }), row({ key: 7, code: 'E', label: 'Extra', isNew: true })];

    expect(lookupChanges(saved, rows, classes).map((c) => `${c.section}: ${c.label}`)).toEqual([
      'Class B: Review cycle 180 → 120 days',
      'B: Moved from 2 to 1',
      'A: Label “A” → “Alpha”',
      'Alpha: No longer offered',
      'Added: Extra (code E)',
      'Deleted: C',
    ]);
  });

  it('lists a link type’s inverse label, and a new value not yet named', () => {
    const saved = [row({ code: 'depends-on', label: 'Depends on', inverse: 'Required by' })];
    const rows = [row({ code: 'depends-on', label: 'Depends on', inverse: 'Needed by' }), row({ key: 3, code: '', label: '', isNew: true })];

    expect(lookupChanges(saved, rows, links).map((c) => `${c.section}: ${c.label}`)).toEqual(['depends-on: Inverse “Required by” → “Needed by”', 'Added: a new link type']);
  });
});
