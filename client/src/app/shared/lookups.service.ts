import { type HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { apiBase, type LookupList, type LookupValue } from '../api/types';

export type LookupCategory = 'SystemType' | 'SystemClass' | 'Environment' | 'LinkType';

const categories: readonly LookupCategory[] = ['SystemType', 'SystemClass', 'Environment', 'LinkType'];

/**
 * The lookup lists the reading screens use (system types, classes with their review cycles, environments, link
 * types), read once, together, when a screen first needs one, and kept for the session. Inactive values are included,
 * so old records still get their labels. They are read up front rather than one by one, because a list first asked
 * for inside another resource's parameters could not start its own request there.
 */
@Injectable({ providedIn: 'root' })
export class LookupsService {
  private readonly lists = new Map<LookupCategory, HttpResourceRef<LookupList | undefined>>(
    categories.map((category) => [category, httpResource<LookupList>(() => `${apiBase}/lookups/${category}`)]),
  );

  /** Whether any list couldn't be read (so labels fall back to codes) and `reload()` would try again. */
  failed(): boolean {
    return [...this.lists.values()].some((list) => list.status() === 'error');
  }

  /** Reads again the lists that failed, and only those: a screen offers this next to its own "Try again". */
  reload(): void {
    for (const list of this.lists.values()) {
      if (list.status() === 'error') {
        list.reload();
      }
    }
  }

  /** Reads a list again (after the Lookups page saved it), so every screen shows its new labels and order. */
  refresh(category: LookupCategory): void {
    this.lists.get(category)!.reload();
  }

  /** The category's values in their sort order; empty until they arrive (or when they can't be read). */
  values(category: LookupCategory): readonly LookupValue[] {
    const list = this.lists.get(category)!;
    return list.hasValue() ? [...(list.value()?.values ?? [])].sort((a, b) => a.sortOrder - b.sortOrder) : [];
  }

  /** The value with this code, compared ignoring case. */
  find(category: LookupCategory, code: string | null | undefined): LookupValue | undefined {
    const wanted = code?.toLowerCase();
    return wanted ? this.values(category).find((value) => value.code.toLowerCase() === wanted) : undefined;
  }

  /** The label for a code, or the code itself when the list doesn't have it (yet). */
  label(category: LookupCategory, code: string | null | undefined): string {
    return this.find(category, code)?.label ?? code ?? '';
  }
}
