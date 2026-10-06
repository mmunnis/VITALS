import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, effect, inject, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export interface RecordName {
  readonly id: string;
  readonly name: string;
  readonly kind: 'system' | 'component';
  /** A system's class. */
  readonly classCode?: string | null;
  readonly templateId?: string;
  readonly templateName?: string;
  /** A component's system. */
  readonly systemName?: string | null;
}

/**
 * The name and kind of a record known only by its id (a "Link to a system" field's target), as a system first and
 * then as a component. Each id is asked about once per session: the answers are forgotten at sign-out, so the next
 * person never sees a name found for the last one. Only GUIDs are asked about; anything else is unknown at once.
 */
@Injectable({ providedIn: 'root' })
export class RecordNames {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly cache = new Map<string, Promise<RecordName | null>>();

  constructor() {
    effect(() => {
      this.auth.user();
      untracked(() => this.cache.clear());
    });
  }

  find(id: string): Promise<RecordName | null> {
    if (!guid.test(id)) {
      return Promise.resolve(null);
    }

    let found = this.cache.get(id);
    if (!found) {
      found = this.read('systems', id).then((system) => system ?? this.read('components', id));
      // A failure (not a 404) is asked again next time.
      found.catch(() => this.cache.delete(id));
      this.cache.set(id, found);
    }

    return found;
  }

  private async read(kind: 'systems' | 'components', id: string): Promise<RecordName | null> {
    try {
      const record = await firstValueFrom(this.http.get<RecordResponse>(`${apiBase}/${kind}/${encodeURIComponent(id)}`));
      return {
        id: record.id,
        name: record.name,
        kind: record.kind,
        classCode: record.classCode,
        templateId: record.templateId,
        templateName: record.templateName,
        systemName: record.systemName,
      };
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        return null;
      }

      throw error;
    }
  }
}
