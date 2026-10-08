import type { ParamMap, Params } from '@angular/router';
import { MAX_QUERY } from './search-text';

/** The Search page's filters, by their names in the URL and the API (`GET search`). */
export const FILTER_KEYS = ['kind', 'type', 'class', 'template', 'owner', 'environment'] as const;
export type FilterKey = (typeof FILTER_KEYS)[number];
export type Filters = Readonly<Record<FilterKey, readonly string[]>>;

/** The most values one filter takes (the API's SearchEndpoints.MaxFilterValues), and the longest value. */
export const MAX_FILTER_VALUES = 50;
export const MAX_FILTER_LENGTH = 200;

/** How results are ordered (the API's `sort`): best match first, the newest first, or by their system's name. */
export const SORTS = ['best', 'newest', 'system'] as const;
export type SortKey = (typeof SORTS)[number];

/** The API pages through the first 1,000 results at most (SearchRequest.MaxResults), up to 100 a page. */
export const MAX_RESULTS = 1000;
export const MAX_PAGE_SIZE = 100;

/**
 * A search as the Search page's URL holds it (sub-project 4 spec 4b: "the query and filters kept in the URL, so a
 * search can be shared and bookmarked"): `/search?q=payroll&kind=knowledgeEntry&class=A&archived=true&sort=newest&page=2`.
 */
export interface SearchState {
  readonly q: string;
  readonly filters: Filters;
  readonly archived: boolean;
  readonly sort: SortKey;
  readonly page: number;
}

export const NO_FILTERS: Filters = { kind: [], type: [], class: [], template: [], owner: [], environment: [] };

/**
 * Reads a search from the URL. Whatever the URL says is only ever text: the query is cut to 200 characters, each
 * filter to 50 distinct values of at most 200 characters (blanks dropped), a sort the API doesn't know is best match,
 * and a page that isn't a whole number from 1 is page 1. The API checks the values themselves.
 */
export function stateFrom(params: ParamMap): SearchState {
  const filters = Object.fromEntries(
    FILTER_KEYS.map((key) => [
      key,
      [...new Set(params.getAll(key).map((value) => value.trim()).filter((value) => value.length > 0 && value.length <= MAX_FILTER_LENGTH))].slice(0, MAX_FILTER_VALUES),
    ]),
  ) as unknown as Filters;
  const page = Number(params.get('page'));
  const sort = SORTS.find((key) => key === params.get('sort')) ?? 'best';
  return {
    // Cut at 200, but never between the two halves of a character (an emoji), which can't be put in a URL.
    q: (params.get('q') ?? '').slice(0, MAX_QUERY).replace(/[\uD800-\uDBFF]$/, ''),
    filters,
    archived: params.get('archived') === 'true',
    sort,
    page: Number.isInteger(page) && page >= 1 ? page : 1,
  };
}

/** The URL's query parameters for a search: only what is set, so a plain search best match first reads `/search?q=payroll`. */
export function queryParamsOf(state: SearchState): Params {
  const params: Params = {};
  if (state.q.trim()) {
    params['q'] = state.q.trim();
  }

  for (const key of FILTER_KEYS) {
    if (state.filters[key].length > 0) {
      params[key] = [...state.filters[key]];
    }
  }

  if (state.archived) {
    params['archived'] = 'true';
  }

  if (state.sort !== 'best') {
    params['sort'] = state.sort;
  }

  if (state.page > 1) {
    params['page'] = String(state.page);
  }

  return params;
}

/** The last page the API serves at this page size: it pages through the first 1,000 results (33 pages of 30). */
export function lastPage(total: number, pageSize: number): number {
  return Math.max(1, Math.min(Math.ceil(Math.min(total, MAX_RESULTS) / pageSize), Math.floor(MAX_RESULTS / pageSize)));
}

/** How many results the pages reach: all of them, or as far as the last page the API serves. */
export function pagedTotal(total: number, pageSize: number): number {
  return Math.min(total, MAX_RESULTS, Math.floor(MAX_RESULTS / pageSize) * pageSize);
}

/** `GET search`'s parameters for a search and page size; a page past the first 1,000 results asks for the last one. */
export function requestParams(state: SearchState, pageSize: number): Record<string, string | string[]> {
  const params: Record<string, string | string[]> = { q: state.q.trim() };
  for (const key of FILTER_KEYS) {
    if (state.filters[key].length > 0) {
      params[key] = [...state.filters[key]];
    }
  }

  if (state.archived) {
    params['archived'] = 'true';
  }

  if (state.sort !== 'best') {
    params['sort'] = state.sort;
  }

  params['page'] = String(Math.min(state.page, Math.floor(MAX_RESULTS / pageSize)));
  params['pageSize'] = String(pageSize);
  return params;
}

/** How many filter values are applied. */
export function appliedCount(filters: Filters): number {
  return FILTER_KEYS.reduce((n, key) => n + filters[key].length, 0);
}

/** The filters with one value added or taken away. */
export function toggled(filters: Filters, key: FilterKey, value: string): Filters {
  const values = filters[key];
  return { ...filters, [key]: values.includes(value) ? values.filter((v) => v !== value) : [...values, value] };
}

/** The filters with one filter's values replaced (a select: one value, or none). */
export function replaced(filters: Filters, key: FilterKey, values: readonly string[]): Filters {
  return { ...filters, [key]: values };
}
