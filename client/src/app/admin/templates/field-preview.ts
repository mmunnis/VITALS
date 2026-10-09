import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { type FieldTree, form } from '@angular/forms/signals';
import { FieldEditor } from '../../fields/field-editor';
import { FIELD_TYPE_REGISTRY } from '../../fields/field-type';
import type { DraftField } from './draft-model';
import { editField, emptyDraft } from './preview-form';

/**
 * "On the edit page" (the editor sample's): the chosen field drawn by its editor as the edit page will show it, live as
 * its settings change. It is a picture: inert, and hidden from screen readers (the settings above say it all).
 */
@Component({
  selector: 'app-field-preview',
  imports: [FieldEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="k"><h3>On the edit page</h3><span class="live">Live</span></div>
    <div class="win" inert aria-hidden="true">
      @if (control(); as control) {
        <app-field-editor [field]="shown()" [control]="control" />
      }
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }
    .k { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); }
    h3 { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .live::before { content: ''; width: var(--s-2); height: var(--s-2); border-radius: 50%; background: var(--c-go); }
    .win { padding: var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-bg); min-width: 0; overflow-x: auto; }
  `,
})
export class FieldPreview {
  private readonly types = inject(FIELD_TYPE_REGISTRY);

  readonly field = input.required<DraftField>();

  protected readonly shown = computed(() => editField(this.field()));

  /** One form, holding the field's empty value under its key: emptied again as the field changes. */
  private readonly model = signal<{ values: Record<string, unknown> }>({ values: {} });
  private readonly form = form(this.model);

  protected readonly control = computed(() => {
    const key = this.field().key || 'field';
    return Object.hasOwn(this.model().values, key) ? (this.form.values as unknown as Record<string, FieldTree<unknown>>)[key]! : null;
  });

  constructor() {
    effect(() => {
      const field = this.field();
      this.model.set({ values: { [field.key || 'field']: emptyDraft(field, this.types) } });
    });
  }
}
