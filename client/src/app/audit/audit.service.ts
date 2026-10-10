import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type AuditSaves, apiBase, type RecordHistory } from '../api/types';

/** Query parameters, each a value or a list (repeated in the address); empty ones are left out. */
export type AuditParams = Readonly<Record<string, string | number | readonly string[] | null | undefined>>;

function params(values: AuditParams): Record<string, string | readonly string[]> {
  const out: Record<string, string | readonly string[]> = {};
  for (const [key, value] of Object.entries(values)) {
    if (value === null || value === undefined || value === '' || (Array.isArray(value) && value.length === 0)) {
      continue;
    }

    out[key] = typeof value === 'number' ? String(value) : (value as string | readonly string[]);
  }

  return out;
}

/**
 * Reading the audit history (sub-project 7): a record's history (`GET records/{id}/history`, for everyone who can read
 * the record) and the Audit log's saves (`GET audit/saves`, Administrators), a page at a time.
 */
@Injectable({ providedIn: 'root' })
export class AuditService {
  private readonly http = inject(HttpClient);

  /** A page of a system's or component's history. */
  history(recordId: string, query: AuditParams): Promise<RecordHistory> {
    return firstValueFrom(this.http.get<RecordHistory>(`${apiBase}/records/${encodeURIComponent(recordId)}/history`, { params: params(query) }));
  }

  /** A page of the Audit log. */
  saves(query: AuditParams): Promise<AuditSaves> {
    return firstValueFrom(this.http.get<AuditSaves>(`${apiBase}/audit/saves`, { params: params(query) }));
  }
}
