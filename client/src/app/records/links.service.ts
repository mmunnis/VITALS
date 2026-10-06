import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordLink } from '../api/types';

/** The longest link note the API accepts. */
export const MAX_LINK_NOTE = 4000;

/**
 * Links between records (spec 1, 4.5): shown on both records, saved on their own, so adding or removing one never
 * touches either record's stamp or someone's open edit.
 */
@Injectable({ providedIn: 'root' })
export class LinksService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/links: the record in the address is the link's From side. */
  add(recordId: string, toRecordId: string, linkTypeCode: string, note: string): Promise<RecordLink> {
    const trimmed = note.trim();
    return firstValueFrom(
      this.http.post<RecordLink>(`${apiBase}/records/${encodeURIComponent(recordId)}/links`, { toRecordId, linkTypeCode, note: trimmed.length > 0 ? trimmed : null }),
    );
  }

  /** DELETE links/{id}: both records stop showing it. */
  remove(linkId: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${apiBase}/links/${encodeURIComponent(linkId)}`));
  }
}
