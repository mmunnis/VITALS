import { Injectable } from '@angular/core';

/**
 * What one screen tells the next about the record it opens: that the record was just created, or what a template
 * update did to it. It is kept in memory and taken once, never put in the address, the history or the browser's storage,
 * so Back, Forward and a reload don't tell it again, and the values a template update moved don't stay behind.
 */
@Injectable({ providedIn: 'root' })
export class Handover {
  private held: { readonly recordId: string; readonly key: string; readonly value: unknown } | null = null;

  /** Leaves something for the page of this record that opens next; whatever was left before goes. */
  give(recordId: string, key: string, value: unknown): void {
    this.held = { recordId: recordId.toLowerCase(), key, value };
  }

  /** Takes what was left for this record under this key; null when nothing was. */
  take<T>(recordId: string | null, key: string): T | null {
    const held = this.held;
    if (!held || recordId?.toLowerCase() !== held.recordId || held.key !== key) {
      return null;
    }

    this.held = null;
    return held.value as T;
  }
}
