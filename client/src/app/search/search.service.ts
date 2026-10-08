import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type QuickSearchResponse, type SearchResponse } from '../api/types';
import { type SearchState, requestParams } from './search-state';

/**
 * Search's reads that aren't a page's own resource (the Search page reads its results with `httpResource`): the top
 * bar's quick results, and how many results a search would have, for "2 results without it".
 */
@Injectable({ providedIn: 'root' })
export class SearchService {
  private readonly http = inject(HttpClient);

  /** `GET search/quick`: up to three of each group, and the totals. */
  quick(q: string): Promise<QuickSearchResponse> {
    return firstValueFrom(this.http.get<QuickSearchResponse>(`${apiBase}/search/quick`, { params: { q } }));
  }

  /** How many results a search has (one hit asked for). */
  async total(state: SearchState): Promise<number> {
    const response = await firstValueFrom(this.http.get<SearchResponse>(`${apiBase}/search`, { params: requestParams({ ...state, page: 1 }, 1) }));
    return response.total;
  }
}
