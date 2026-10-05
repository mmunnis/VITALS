import { httpResource } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { apiBase, type TemplateSummary } from '../api/types';

/** The templates' names and descriptions (a component's kind is its template's name), read once per session. */
@Injectable({ providedIn: 'root' })
export class TemplatesService {
  private readonly list = httpResource<TemplateSummary[]>(() => ({ url: `${apiBase}/templates`, params: { includeArchived: true } }));

  /** The template with this id, once the list has arrived. */
  find(id: string | null | undefined): TemplateSummary | undefined {
    return id && this.list.hasValue() ? this.list.value()?.find((t) => t.id === id) : undefined;
  }
}
