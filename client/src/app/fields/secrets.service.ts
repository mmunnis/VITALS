import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RevealedSecret } from '../api/types';

/** Reading a stored secret value. Every reveal is audited by the API; the answer is never cached. */
@Injectable({ providedIn: 'root' })
export class SecretsService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/secrets/{fieldKey}/{valueId}/reveal: the value, for Editors and Administrators. */
  async reveal(recordId: string, fieldKey: string, valueId: string): Promise<string> {
    const path = [recordId, 'secrets', fieldKey, valueId].map(encodeURIComponent).join('/');
    const revealed = await firstValueFrom(this.http.post<RevealedSecret>(`${apiBase}/records/${path}/reveal`, null));
    return revealed.value;
  }
}
