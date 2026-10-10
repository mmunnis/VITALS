import { NO_FILTERS, auditRequest, filterWords } from './audit-log-words';

describe('audit-log-words', () => {
  it('asks the API for the filters: an action as its actions, a person by user name or who, days in the reader’s time zone', () => {
    expect(auditRequest({ q: ' harbor ', area: 'records', action: 'archived', person: 'dwhitfield', from: '2026-09-11', to: '2026-10-10' })).toEqual({
      q: 'harbor',
      area: 'records',
      action: ['archive', 'restore'],
      userName: 'dwhitfield',
      who: null,
      from: new Date(2026, 8, 11).toISOString(),
      to: new Date(2026, 9, 11).toISOString(),
    });
    expect(auditRequest({ ...NO_FILTERS, person: 'sys' })).toMatchObject({ userName: null, who: 'automatic', action: [] });
    expect(auditRequest({ ...NO_FILTERS, person: 'none' })).toMatchObject({ userName: null, who: 'noAccount' });
    expect(auditRequest(NO_FILTERS)).toEqual({ q: null, area: null, action: [], userName: null, who: null, from: null, to: null });
  });

  it('says the filters in words', () => {
    const person = (p: string) => (p === 'dwhitfield' ? 'Dana Whitfield' : p);

    expect(filterWords({ q: 'payroll', area: 'users', action: '', person: '', from: '', to: '' }, person, '2026-10-10')).toBe('text “payroll”, area Users and roles');
    expect(filterWords({ ...NO_FILTERS, action: 'signin', person: 'dwhitfield', from: '2026-09-11' }, person, '2026-10-10', ' · ')).toBe('action Signed in · person Dana Whitfield · Sep 11 to today');
    expect(filterWords({ ...NO_FILTERS, to: '2025-12-31' }, person, '2026-10-10')).toBe('the start to Dec 31, 2025');
  });
});
