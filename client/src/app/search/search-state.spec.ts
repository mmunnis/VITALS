import { convertToParamMap } from '@angular/router';
import { NO_FILTERS, appliedCount, lastPage, pagedTotal, queryParamsOf, replaced, requestParams, stateFrom, toggled } from './search-state';

describe('search state', () => {
  it('reads a search from the URL', () => {
    const state = stateFrom(convertToParamMap({ q: 'payroll', kind: ['knowledgeEntry', 'attachment'], class: 'A', archived: 'true', sort: 'newest', page: '2' }));

    expect(state).toEqual({
      q: 'payroll',
      filters: { kind: ['knowledgeEntry', 'attachment'], type: [], class: ['A'], template: [], owner: [], environment: [] },
      archived: true,
      sort: 'newest',
      page: 2,
    });
    expect(stateFrom(convertToParamMap({ sort: 'system' })).sort).toBe('system');
  });

  it('keeps what a URL says within the API’s limits, and only as text', () => {
    const state = stateFrom(
      convertToParamMap({
        q: 'x'.repeat(300),
        owner: ['  Dana  ', 'Dana', '', 'o'.repeat(201), ...Array.from({ length: 60 }, (_, i) => `owner ${i}`)],
        archived: 'yes',
        sort: 'oldest',
        page: '-3',
      }),
    );

    expect(state.q).toHaveLength(200);
    expect(state.filters.owner).toHaveLength(50);
    expect(state.filters.owner[0]).toBe('Dana');
    expect(state.archived).toBe(false);
    expect(state.sort).toBe('best');
    expect(state.page).toBe(1);
    expect(stateFrom(convertToParamMap({ page: '2.5' })).page).toBe(1);
    // Never half of a character at the cut, which no URL can hold.
    const cut = stateFrom(convertToParamMap({ q: `${'x'.repeat(199)}😀` })).q;
    expect(cut).toBe('x'.repeat(199));
    expect(() => encodeURIComponent(cut)).not.toThrow();
  });

  it('writes only what is set into the URL', () => {
    expect(queryParamsOf({ q: ' payroll ', filters: NO_FILTERS, archived: false, sort: 'best', page: 1 })).toEqual({ q: 'payroll' });
    expect(queryParamsOf({ q: 'payroll', filters: { ...NO_FILTERS, environment: ['Production'] }, archived: true, sort: 'system', page: 3 })).toEqual({
      q: 'payroll',
      environment: ['Production'],
      archived: 'true',
      sort: 'system',
      page: '3',
    });
  });

  it('asks the API for a page within the first 1,000 results', () => {
    const state = { q: 'payroll', filters: { ...NO_FILTERS, kind: ['field'] }, archived: false, sort: 'best', page: 90 } as const;

    expect(requestParams(state, 25)).toEqual({ q: 'payroll', kind: ['field'], page: '40', pageSize: '25' });
    expect(requestParams({ ...state, page: 2, archived: true, sort: 'newest' }, 30)).toEqual({ q: 'payroll', kind: ['field'], archived: 'true', sort: 'newest', page: '2', pageSize: '30' });
    expect(lastPage(5_000, 25)).toBe(40);
    expect(lastPage(0, 25)).toBe(1);
    expect(lastPage(26, 25)).toBe(2);
    expect(lastPage(5_000, 30)).toBe(33);
    expect(pagedTotal(5_000, 30)).toBe(990);
    expect(pagedTotal(42, 30)).toBe(42);
  });

  it('adds, takes away and replaces filter values', () => {
    const one = toggled(NO_FILTERS, 'kind', 'field');
    const two = toggled(one, 'kind', 'system');

    expect(two.kind).toEqual(['field', 'system']);
    expect(toggled(two, 'kind', 'field').kind).toEqual(['system']);
    expect(replaced(two, 'owner', ['Dana']).owner).toEqual(['Dana']);
    expect(appliedCount(replaced(two, 'owner', ['Dana']))).toBe(3);
    expect(NO_FILTERS.kind).toEqual([]);
  });
});
