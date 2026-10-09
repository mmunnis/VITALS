import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  type SaveTemplateDraftRequest,
  type TemplateAppliesTo,
  type TemplateDetails,
  type TemplateEditor,
  type TemplateRecords,
  type TemplateReview,
  type TemplateSummary,
  apiBase,
} from '../../api/types';

/**
 * The template editor's requests (the admin screens spec 4.5), for Administrators: a new template as a draft, its name
 * and description, archiving and restoring, the draft (read, saved with its stamp, discarded), the publish review,
 * publishing, bringing in a version published meanwhile, and the records made with a template.
 */
@Injectable({ providedIn: 'root' })
export class TemplatesApi {
  private readonly http = inject(HttpClient);

  /** A new template, which starts as a draft. */
  create(name: string, appliesTo: TemplateAppliesTo): Promise<TemplateEditor> {
    return firstValueFrom(this.http.post<TemplateEditor>(`${apiBase}/templates/drafts`, { name, appliesTo }));
  }

  details(id: string, name: string, description: string | null): Promise<TemplateSummary> {
    return firstValueFrom(this.http.put<TemplateSummary>(`${apiBase}/templates/${id}/details`, { name, description }));
  }

  archive(id: string): Promise<TemplateSummary> {
    return firstValueFrom(this.http.delete<TemplateSummary>(`${apiBase}/templates/${id}`));
  }

  restore(id: string): Promise<TemplateSummary> {
    return firstValueFrom(this.http.post<TemplateSummary>(`${apiBase}/templates/${id}/restore`, {}));
  }

  editor(id: string): Promise<TemplateEditor> {
    return firstValueFrom(this.http.get<TemplateEditor>(`${apiBase}/templates/${id}/draft`));
  }

  saveDraft(id: string, request: SaveTemplateDraftRequest): Promise<TemplateEditor> {
    return firstValueFrom(this.http.put<TemplateEditor>(`${apiBase}/templates/${id}/draft`, request));
  }

  discard(id: string, stamp: string): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${apiBase}/templates/${id}/draft`, { params: { concurrencyStamp: stamp } }));
  }

  review(id: string): Promise<TemplateReview> {
    return firstValueFrom(this.http.get<TemplateReview>(`${apiBase}/templates/${id}/draft/review`));
  }

  publish(id: string, stamp: string): Promise<TemplateDetails> {
    return firstValueFrom(this.http.post<TemplateDetails>(`${apiBase}/templates/${id}/draft/publish`, { concurrencyStamp: stamp }));
  }

  bringIn(id: string, stamp: string, version: number): Promise<TemplateEditor> {
    return firstValueFrom(this.http.post<TemplateEditor>(`${apiBase}/templates/${id}/draft/bring-in`, { concurrencyStamp: stamp, version }));
  }

  records(id: string, page: number, pageSize: number, olderThan: number | null): Promise<TemplateRecords> {
    const params: Record<string, number> = { page, pageSize };
    if (olderThan !== null) {
      params['olderThan'] = olderThan;
    }

    return firstValueFrom(this.http.get<TemplateRecords>(`${apiBase}/templates/${id}/records`, { params }));
  }
}
