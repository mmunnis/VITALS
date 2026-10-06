import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry } from '../api/types';
import { prepareRichText } from '../fields/rich-text';
import { formatMoment } from '../shared/dates';
import { Icon } from '../shared/icon';

/** The anchor of an entry on its record's page: "kb-0031". */
export function entryAnchor(entry: Pick<KnowledgeEntry, 'displayNumber'>): string {
  return entry.displayNumber.toLowerCase();
}

/**
 * A record's common problems and solutions, newest first, including its components' (each names the component it is
 * on). Each entry's title opens and closes it; all start open. Symptoms, cause and solution are rich text. Editors
 * get an Edit button on each.
 */
@Component({
  selector: 'app-knowledge-entries',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (entry of shown(); track entry.id) {
      <article class="kb" [id]="entry.anchor">
        <span class="kbplate" aria-hidden="true"><span class="kbplate__k">KB</span><span class="kbplate__v">{{ entry.number }}</span></span>
        <div>
          <h3 class="kb__title">
            <button class="kb__toggle" type="button" [attr.aria-expanded]="!closed().has(entry.id)" [attr.aria-controls]="entry.anchor + '-body'" (click)="toggle(entry.id)">
              <app-icon name="chev" size="xs" /><span><span class="sr-only">{{ entry.displayNumber }} </span>{{ entry.title }}</span>
            </button>
          </h3>
          <p class="kb__meta">
            @if (entry.onComponent) {
              <a class="kb__comp" [routerLink]="['/components', entry.recordId]"><app-icon name="layers" size="xs" />{{ entry.recordName }}</a>
            }
            <span>{{ entry.date }} · {{ entry.createdBy }}</span>
            @if (entry.tags.length > 0) {
              <span class="kb__tags">
                @for (tag of entry.tags; track tag) {
                  <span class="tagchip">{{ tag }}</span>
                }
              </span>
            }
            @if (canEdit()) {
              <button class="btn btn--sm btn--quiet kb__edit" type="button" (click)="edit.emit(entry.source)"><app-icon name="edit" size="xs" />Edit<span class="sr-only"> {{ entry.displayNumber }}</span></button>
            }
          </p>
          <dl class="kb__body" [id]="entry.anchor + '-body'" [hidden]="closed().has(entry.id)">
            @if (entry.symptoms) {
              <dt class="label">Symptoms</dt><dd class="rte" [innerHTML]="entry.symptoms"></dd>
            }
            @if (entry.cause) {
              <dt class="label">Cause</dt><dd class="rte" [innerHTML]="entry.cause"></dd>
            }
            <dt class="label">Solution</dt><dd class="rte" [innerHTML]="entry.solution"></dd>
          </dl>
        </div>
      </article>
    }
  `,
})
export class KnowledgeEntries {
  private readonly document = inject(DOCUMENT);

  readonly entries = input.required<readonly KnowledgeEntry[]>();

  /** The record whose page this is: entries on other records (its components) name them. */
  readonly recordId = input.required<string>();

  /** Editors may edit an entry (in the knowledge drawer). */
  readonly canEdit = input(false);

  /** "Edit" was pressed on an entry. */
  readonly edit = output<KnowledgeEntry>();

  protected readonly closed = signal<ReadonlySet<string>>(new Set());

  protected readonly shown = computed(() =>
    this.entries().map((entry) => ({
      ...entry,
      source: entry,
      anchor: entryAnchor(entry),
      number: entry.displayNumber.replace(/^KB-/, ''),
      date: formatMoment(entry.createdAt),
      onComponent: entry.recordId !== this.recordId(),
      symptoms: entry.symptoms ? prepareRichText(entry.symptoms, this.document) : null,
      cause: entry.cause ? prepareRichText(entry.cause, this.document) : null,
      solution: prepareRichText(entry.solution, this.document),
    })),
  );

  /** Opens an entry (the page does this for one opened from the Knowledge list). */
  open(id: string): void {
    this.closed.update((closed) => new Set([...closed].filter((c) => c !== id)));
  }

  protected toggle(id: string): void {
    this.closed.update((closed) => (closed.has(id) ? new Set([...closed].filter((c) => c !== id)) : new Set([...closed, id])));
  }
}
