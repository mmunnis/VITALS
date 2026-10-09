import { ChangeDetectionStrategy, Component, ElementRef, afterRenderEffect, computed, effect, inject, input, signal } from '@angular/core';
import { type FieldTree, form } from '@angular/forms/signals';
import type { TemplateDefinition } from '../../api/types';
import { FIELD_TYPE_REGISTRY, type FieldMarks } from '../../fields/field-type';
import { EditSectionView } from '../../records/edit/edit-section';
import { type DraftModel, aspects, baseField } from './draft-model';
import { emptyValues, previewSections } from './preview-form';

const NO_STATUS = { errors: 0, todo: 0, edited: false, empty: false };

/**
 * Preview (the admin screens spec 4.3 and the editor sample's view): the edit page of a new record made with the draft,
 * drawn by the edit page's own sections and editors, with what the draft adds and changes marked, and its sections
 * with how many fields each has, and the field chosen in Fields outlined. It is a picture: inert, and nothing typed is
 * saved.
 */
@Component({
  selector: 'app-template-preview',
  imports: [EditSectionView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pframe__strip">
      <h2>Preview · the edit page of a new {{ name() }}</h2>
      <span class="plegend">
        @if (base()) {
          <span class="addmark">New in v{{ next() }}</span><span class="edited">Changed</span>
        }
        <span class="live">Built from the draft</span>
      </span>
    </div>
    <div class="pframe__body" inert>
      <div class="phead">
        <span class="cls" aria-hidden="true">?</span>
        <div>
          <h3>New {{ name() }}</h3>
          <p>{{ name() }} v{{ next() }} (draft) · nothing typed here is saved</p>
        </div>
      </div>
      <div class="pgrid">
        <div class="pform">
          @if (ready()) {
            @for (s of sections(); track s.key; let i = $index) {
              <app-edit-section [section]="s" [number]="number(i)" [values]="values()" [marks]="marks()" [status]="status" [templateName]="name()" />
            }
          }
        </div>
        <div class="poutline">
          <h3 id="pv-sections">Sections</h3>
          <ol aria-labelledby="pv-sections">
            @for (s of model().sections; track s.key; let i = $index) {
              <li><span class="rsec__no">{{ number(i) }}</span><span>{{ s.title || 'Untitled section' }}</span><span class="n">{{ counts()[i] }}</span></li>
            }
          </ol>
        </div>
      </div>
    </div>
  `,
  styleUrl: './template-preview.css',
})
export class TemplatePreview {
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly model = input.required<DraftModel>();
  /** The key of the field chosen in Fields, outlined here. */
  readonly selected = input<string | null>(null);
  readonly base = input<TemplateDefinition | null>(null);
  readonly name = input.required<string>();
  readonly next = input.required<number>();

  protected readonly status = NO_STATUS;
  protected readonly sections = computed(() => previewSections(this.model(), this.types));
  /** One form for the new record: every field empty, emptied again as the draft changes. */
  private readonly record = signal<{ values: Record<string, unknown> }>({ values: {} });
  private readonly form = form(this.record);
  protected readonly values = computed(() => this.form.values as unknown as FieldTree<Record<string, unknown>>);
  /** Every section's fields have their empty values in the form (until then, nothing is drawn). */
  protected readonly ready = computed(() => this.model().sections.every((s) => s.fields.every((f) => Object.hasOwn(this.record().values, f.key))));

  constructor() {
    effect(() => this.record.set({ values: emptyValues(this.model(), this.types) }));
    afterRenderEffect(() => {
      const key = this.selected();
      this.ready();
      for (const field of this.host.nativeElement.querySelectorAll('.field')) {
        field.classList.toggle('is-previewed', !!key && field.id === `w-${key}`);
      }
    });
  }

  /** Each field's marks: required, and new in the draft or changed in it. */
  protected readonly marks = computed(() => {
    const base = this.base();
    const fields = new Map(this.model().sections.flatMap((s) => s.fields.map((f) => [f.key, { field: f, section: s.key }] as const)));
    return (key: string): FieldMarks => {
      const found = fields.get(key);
      const isNew = !!base && !baseField(base, key);
      const changed = !!base && !!found && !isNew && aspects(found.field, found.section, base).length > 0;
      return {
        required: !!found?.field.required,
        local: false,
        edited: false,
        todo: false,
        draft: isNew ? { kind: 'new', text: `New in v${this.next()}` } : changed ? { kind: 'changed', text: 'Changed' } : null,
      };
    };
  });

  /** "2", "6 · 1 new": each section's fields, and how many the draft adds. */
  protected readonly counts = computed(() =>
    this.model().sections.map((s) => {
      const added = this.base() ? s.fields.filter((f) => !baseField(this.base(), f.key)).length : 0;
      return `${s.fields.length}${added > 0 ? ` · ${added} new` : ''}`;
    }),
  );

  protected number(index: number): string {
    return String(index + 1).padStart(2, '0');
  }
}
