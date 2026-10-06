import { type Signal, computed, signal } from '@angular/core';
import type { Attachment } from '../api/types';

/** Where a new secret value is on its way: typed on the page, refused when it was sent, or stored. */
export type PendingState = 'typed' | 'failed' | 'stored';

/** A secret value typed on the edit page, addressed as the API addresses it: field key and the secret's id. */
export interface PendingSecret {
  readonly fieldKey: string;
  readonly valueId: string;
  readonly value: string;
  readonly state: PendingState;
  /** Why it wasn't stored, when it was refused. */
  readonly problem: string | null;
}

/**
 * New secret values typed on the edit page (spec 2, section 3). They are never part of the record's values: the page
 * saves the record first, then sends each one with `PUT records/{id}/secrets/{fieldKey}/{valueId}`. They live only
 * here, in memory, and go when the page goes; nothing is kept in the browser.
 */
export class PendingSecrets {
  private readonly entries = signal<ReadonlyMap<string, PendingSecret>>(new Map());

  /** Every value typed, refused or just stored. */
  readonly all = computed(() => [...this.entries().values()]);

  /** The values still to send: typed, or refused and kept for another try. */
  readonly unsent = computed(() => this.all().filter((entry) => entry.state !== 'stored'));

  get(fieldKey: string, valueId: string): PendingSecret | undefined {
    return this.entries().get(keyOf(fieldKey, valueId));
  }

  /** Records what was typed; an empty value takes the entry away. */
  type(fieldKey: string, valueId: string, value: string): void {
    this.change((entries) => {
      if (value === '') {
        entries.delete(keyOf(fieldKey, valueId));
      } else {
        entries.set(keyOf(fieldKey, valueId), { fieldKey, valueId, value, state: 'typed', problem: null });
      }
    });
  }

  /** The value was stored: it leaves the page, and the editor says so. */
  stored(fieldKey: string, valueId: string): void {
    this.change((entries) => entries.set(keyOf(fieldKey, valueId), { fieldKey, valueId, value: '', state: 'stored', problem: null }));
  }

  /** Sending the value failed: it stays on the page for another try. */
  failed(fieldKey: string, valueId: string, problem: string): void {
    this.change((entries) => {
      const entry = entries.get(keyOf(fieldKey, valueId));
      if (entry) {
        entries.set(keyOf(fieldKey, valueId), { ...entry, state: 'failed', problem });
      }
    });
  }

  /** Forgets one value ("Discard the new value"), or all of them. */
  discard(fieldKey?: string, valueId?: string): void {
    this.change((entries) => (fieldKey && valueId ? entries.delete(keyOf(fieldKey, valueId)) : entries.clear()));
  }

  /** Keeps only the entries that still match a secret in the record (a removed secret takes its value with it). */
  keep(present: (fieldKey: string, valueId: string) => boolean): void {
    this.change((entries) => {
      for (const [key, entry] of entries) {
        if (!present(entry.fieldKey, entry.valueId)) {
          entries.delete(key);
        }
      }
    });
  }

  private change(apply: (entries: Map<string, PendingSecret>) => unknown): void {
    const next = new Map(this.entries());
    apply(next);
    this.entries.set(next);
  }
}

function keyOf(fieldKey: string, valueId: string): string {
  return `${fieldKey}/${valueId.toLowerCase()}`;
}

/**
 * What the editors on one edit page share, provided by that page: the record's id and name and its attachments (an
 * attachment field offers the record's files, and uploads new ones to it), the secret values typed so far, and sending
 * the refused ones again.
 */
export abstract class EditContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly recordName: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
  abstract readonly secrets: PendingSecrets;

  /** Sends the secret values that were refused again ("Try again"). */
  abstract retrySecrets(): void;
}
