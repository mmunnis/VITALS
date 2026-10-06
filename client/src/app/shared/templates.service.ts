import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type TemplateSummary } from '../api/types';

/** The templates' names and descriptions (a component's kind is its template's name), read once per session. */
@Injectable({ providedIn: 'root' })
export class TemplatesService {
  private readonly http = inject(HttpClient);
  private readonly list = httpResource<TemplateSummary[]>(() => ({ url: `${apiBase}/templates`, params: { includeArchived: true } }));

  /** The template with this id, once the list has arrived. */
  find(id: string | null | undefined): TemplateSummary | undefined {
    return id && this.list.hasValue() ? this.list.value()?.find((t) => t.id === id) : undefined;
  }

  /** Every template, archived ones too, read afresh (the create dialog offers the active ones of a kind). */
  load(): Promise<TemplateSummary[]> {
    return firstValueFrom(this.http.get<TemplateSummary[]>(`${apiBase}/templates`, { params: { includeArchived: true } }));
  }
}
