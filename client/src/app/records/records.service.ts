import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordResponse, type Schemas } from '../api/types';

export type RecordKind = 'system' | 'component';
export type CreateSystemRequest = Schemas['CreateSystemRequest'];
export type CreateComponentRequest = Schemas['CreateComponentRequest'];
export type UpgradeTemplateResponse = Schemas['UpgradeTemplateResponse'];

function collection(kind: RecordKind): string {
  return kind === 'system' ? 'systems' : 'components';
}

/**
 * Writing systems and components (spec 5): create, the whole-record save, archive, restore and the template upgrade.
 * Thin, as ReviewsService is: each call is one request, and its failure is the HttpErrorResponse for the page to read
 * (shared/problems.ts). The antiforgery retry covers every one of them.
 */
@Injectable({ providedIn: 'root' })
export class RecordsService {
  private readonly http = inject(HttpClient);

  /** GET systems/{id} or components/{id}: the record as it is now. */
  get(kind: RecordKind, id: string): Promise<RecordResponse> {
    return firstValueFrom(this.http.get<RecordResponse>(`${apiBase}/${collection(kind)}/${encodeURIComponent(id)}`));
  }

  /** PUT systems/{id} or components/{id}: saves the whole record. */
  update(kind: RecordKind, id: string, request: Schemas['UpdateSystemRequest'] | Schemas['UpdateComponentRequest']): Promise<RecordResponse> {
    return firstValueFrom(this.http.put<RecordResponse>(`${apiBase}/${collection(kind)}/${encodeURIComponent(id)}`, request));
  }

  /** POST systems: a new system on its template's current version. */
  createSystem(request: CreateSystemRequest): Promise<RecordResponse> {
    return firstValueFrom(this.http.post<RecordResponse>(`${apiBase}/systems`, request));
  }

  /** POST systems/{id}/components: a new component of the system. */
  createComponent(systemId: string, request: CreateComponentRequest): Promise<RecordResponse> {
    return firstValueFrom(this.http.post<RecordResponse>(`${apiBase}/systems/${encodeURIComponent(systemId)}/components`, request));
  }

  /** DELETE systems/{id} or components/{id}: archives it with its components, as one batch. */
  archive(kind: RecordKind, id: string): Promise<RecordResponse> {
    return firstValueFrom(this.http.delete<RecordResponse>(`${apiBase}/${collection(kind)}/${encodeURIComponent(id)}`));
  }

  /** POST records/{id}/restore: brings it back with the components archived together with it. */
  restore(id: string): Promise<RecordResponse> {
    return firstValueFrom(this.http.post<RecordResponse>(`${apiBase}/records/${encodeURIComponent(id)}/restore`, null));
  }

  /** POST records/{id}/upgrade-template: the record on its template's newest version, and values that break its rules. */
  upgradeTemplate(id: string, concurrencyStamp: string): Promise<UpgradeTemplateResponse> {
    return firstValueFrom(this.http.post<UpgradeTemplateResponse>(`${apiBase}/records/${encodeURIComponent(id)}/upgrade-template`, { concurrencyStamp }));
  }
}
