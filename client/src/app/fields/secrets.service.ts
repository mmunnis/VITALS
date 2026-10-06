import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RevealedSecret } from '../api/types';

/**
 * Stored secret values: reading one (every reveal is audited by the API; the answer is never cached) and storing a new
 * one, which the edit page does after the record is saved (the secret must be in the saved record first).
 */
@Injectable({ providedIn: 'root' })
export class SecretsService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/secrets/{fieldKey}/{valueId}/reveal: the value, for Editors and Administrators. */
  async reveal(recordId: string, fieldKey: string, valueId: string): Promise<string> {
    const path = [recordId, 'secrets', fieldKey, valueId].map(encodeURIComponent).join('/');
    const revealed = await firstValueFrom(this.http.post<RevealedSecret>(`${apiBase}/records/${path}/reveal`, null));
    return revealed.value;
  }

  /** PUT records/{id}/secrets/{fieldKey}/{valueId}: stores a new value, encrypted (Editors and Administrators). */
  async store(recordId: string, fieldKey: string, valueId: string, value: string): Promise<void> {
    const path = [recordId, 'secrets', fieldKey, valueId].map(encodeURIComponent).join('/');
    await firstValueFrom(this.http.put<void>(`${apiBase}/records/${path}`, { value }));
  }
}
