import { ChangeDetectionStrategy, Component, PendingTasks, ViewContainerRef, computed, effect, inject, input, inputBinding, untracked, viewChild } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { type EditField, FIELD_TYPE_REGISTRY, type FieldMarks, entryOf } from './field-type';

/**
 * Edits one value by its field's type: it asks the registry for the type's editor, loads it the first time (the rich
 * text editor is a chunk of its own) and creates it here with its inputs bound (`ViewContainerRef.createComponent` with
 * `inputBinding`, which, unlike NgComponentOutlet, keeps them live). Unknown types get the read-only editor.
 */
@Component({
  selector: 'app-field-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<ng-container #slot />`,
  styles: `:host { display: block; min-width: 0; }`,
})
export class FieldEditor {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);
  private readonly pending = inject(PendingTasks);
  private readonly slot = viewChild.required('slot', { read: ViewContainerRef });

  readonly field = input.required<EditField>();
  readonly control = input.required<FieldTree<unknown>>();
  readonly marks = input<FieldMarks | null>(null);
  readonly ariaLabel = input<string | null>(null);

  private readonly type = computed(() => this.field().type);

  constructor() {
    // A new editor only when the type changes; the inputs follow the field, its node and its marks as they change.
    effect((onCleanup) => {
      const type = this.type();
      const slot = this.slot();
      let current = true;
      onCleanup(() => {
        current = false;
        slot.clear();
      });

      untracked(() =>
        this.pending.run(async () => {
          const editor = await entryOf(this.registry, type).editor();
          if (current) {
            slot.createComponent(editor, {
              bindings: [
                inputBinding('field', this.field),
                inputBinding('control', this.control),
                inputBinding('marks', this.marks),
                inputBinding('ariaLabel', this.ariaLabel),
              ],
            });
          }
        }),
      );
    });
  }
}
