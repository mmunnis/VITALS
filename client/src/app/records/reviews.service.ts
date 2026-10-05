import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type AddedReview, apiBase } from '../api/types';

/** The longest review note the API accepts. */
export const MAX_NOTE_LENGTH = 4000;

/** Reviews of records. A review never changes the record's stamp, so it never conflicts with someone's open edit. */
@Injectable({ providedIn: 'root' })
export class ReviewsService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/reviews ("Mark reviewed"), with an optional note: the review and the record's new review dates. */
  markReviewed(recordId: string, note: string): Promise<AddedReview> {
    const trimmed = note.trim();
    return firstValueFrom(this.http.post<AddedReview>(`${apiBase}/records/${encodeURIComponent(recordId)}/reviews`, { note: trimmed.length > 0 ? trimmed : null }));
  }
}
