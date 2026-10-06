import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type KnowledgeEntry } from '../api/types';

/** What an entry says: its title, symptoms, cause and solution (rich text) and its tags. */
export interface EntryText {
  readonly title: string;
  readonly symptoms: string | null;
  readonly cause: string | null;
  readonly solution: string;
  readonly tags: readonly string[];
}

/**
 * Knowledge entries (spec 1, 4.5): each is saved on its own, so adding or editing one never touches its record or
 * conflicts with someone's open edit of it. Two people editing the same entry can conflict (409 with its stamp).
 */
@Injectable({ providedIn: 'root' })
export class KnowledgeService {
  private readonly http = inject(HttpClient);

  /** POST records/{id}/knowledge-entries: files the entry on a system or component, with the next KB number. */
  add(recordId: string, entry: EntryText): Promise<KnowledgeEntry> {
    return firstValueFrom(this.http.post<KnowledgeEntry>(`${apiBase}/records/${encodeURIComponent(recordId)}/knowledge-entries`, entry));
  }

  /** PUT knowledge-entries/{id}: the whole entry, with the stamp it was read with. */
  update(id: string, entry: EntryText, concurrencyStamp: string): Promise<KnowledgeEntry> {
    return firstValueFrom(this.http.put<KnowledgeEntry>(`${apiBase}/knowledge-entries/${encodeURIComponent(id)}`, { ...entry, concurrencyStamp }));
  }

  /** GET knowledge-entries/{id}: the entry as it is now. */
  get(id: string): Promise<KnowledgeEntry> {
    return firstValueFrom(this.http.get<KnowledgeEntry>(`${apiBase}/knowledge-entries/${encodeURIComponent(id)}`));
  }
}
