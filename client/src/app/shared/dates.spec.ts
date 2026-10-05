import { ago, daysAgo, daysBetween, daysFrom, formatDay, formatShortDay, isoDay, relativeDays, severityOf } from './dates';

describe('dates', () => {
  const now = new Date('2026-10-03T23:30:00Z');

  it('counts days on the UTC calendar, as the API does', () => {
    expect(isoDay(now)).toBe('2026-10-03');
    expect(daysBetween('2026-10-03', '2026-10-09')).toBe(6);
    expect(daysBetween('2026-10-03', '2026-09-30')).toBe(-3);
    expect(daysBetween('2026-03-07', '2026-03-09')).toBe(2);
    expect(daysFrom(now, '2026-11-02')).toBe(30);
    expect(daysFrom(now, '2026-08-23T15:00:00Z')).toBe(-41);
  });

  it('writes calendar days the same way in every time zone', () => {
    expect(formatDay('2026-10-15')).toBe('Oct 15, 2026');
    expect(formatDay('2027-01-01')).toBe('Jan 1, 2027');
    expect(formatShortDay('2026-10-31')).toBe('Oct 31');
  });

  it('says how long ago something happened', () => {
    expect([0, 1, 41].map(daysAgo)).toEqual(['today', 'yesterday', '41 days ago']);
    expect([2, 15, 21, 44, 62, 81, 145, 334, 400, 800].map(ago)).toEqual([
      '2 days ago', '2 weeks ago', '3 weeks ago', '6 weeks ago', '2 months ago', '3 months ago', '5 months ago', '11 months ago', 'a year ago', '2 years ago',
    ]);
  });

  it('says how far a date is from today', () => {
    expect([0, 1, 6, -1, -3].map(relativeDays)).toEqual(['today', 'tomorrow', 'in 6 days', 'yesterday', '3 days ago']);
  });

  it('colours a date by how close it is: 7 days critical, 30 a warning, 90 upcoming', () => {
    expect([-5, 0, 7, 8, 30, 31, 90, 91].map(severityOf)).toEqual(['crit', 'crit', 'crit', 'warn', 'warn', 'upcoming', 'upcoming', 'ok']);
  });
});
