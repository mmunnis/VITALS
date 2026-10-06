import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { FieldEditor } from '../../fields/field-editor';
import type { FieldMarks } from '../../fields/field-type';
import { Icon } from '../../shared/icon';
import type { EditItem, EditSection } from './edit-model';
import type { SectionStatus } from './edit-outline';

/** A run of fields shown the same way: in the two-column grid, or one block (a table or cards) on its own. */
type EditGroup = { readonly kind: 'grid'; readonly items: readonly EditItem[] } | { readonly kind: 'block'; readonly item: EditItem };

/**
 * One section of the edit page (the sample's fieldsets): its number and title, "This record only" for the record's own,
 * where it stands (problems, "Edited"), and its fields, each edited by its type. Fields that sit in the grid share it
 * until a block (servers, contacts, certificates, secrets, tables) comes between. A section that holds only servers or
 * contacts is titled by the section, with the field's help under the title, as in the sample.
 */
@Component({
  selector: 'app-edit-section',
  imports: [FieldEditor, Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = section();
    <section class="fset" [class.fset--local]="s.local" [id]="'es-' + s.key" [attr.aria-labelledby]="'eh-' + s.key">
      <div class="fset__head">
        <span class="rsec__no">{{ number() }}</span>
        <h2 class="rsec__title" [id]="'eh-' + s.key" tabindex="-1">{{ s.title }}</h2>
        @if (alone()?.field?.required) {
          <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span>
        }
        @if (s.local) {
          <span class="local"><app-icon name="plus" size="xs" />This record only</span>
        }
        <span class="fset__end">
          @if (status().errors > 0) {
            <span class="st st--err"><app-icon name="alert" size="xs" />{{ status().errors }} {{ status().errors === 1 ? 'error' : 'errors' }}</span>
          } @else if (status().edited) {
            <span class="edited">Edited</span>
          }
        </span>
        @if (s.local) {
          <p class="fset__desc">Not part of the {{ templateName() }} template. Other records don’t get these fields.</p>
        } @else if (alone()?.field?.help; as help) {
          <p class="fset__desc">{{ help }}</p>
        }
      </div>
      <div class="fset__body">
        @for (group of groups(); track $index) {
          @if (group.kind === 'grid') {
            <div class="fgrid">
              @for (item of group.items; track item.field.key) {
                <div class="field" [id]="'w-' + item.field.key" [class.span-2]="item.layout !== 'inline'">
                  <app-field-editor [field]="item.field" [control]="control(item)" [marks]="marks()(item.field.key)" />
                  <ng-container *ngTemplateOutlet="remove; context: { $implicit: item }" />
                </div>
              }
            </div>
          } @else {
            <div class="field" [id]="'w-' + group.item.field.key">
              <app-field-editor [field]="group.item.field" [control]="control(group.item)" [marks]="marks()(group.item.field.key)" />
              <ng-container *ngTemplateOutlet="remove; context: { $implicit: group.item }" />
            </div>
          }
        }
      </div>
    </section>

    <ng-template #remove let-item>
      @if (removable()(item.field.key)) {
        <button class="linkbtn field-remove" type="button" (click)="removed.emit(item.field.key)">Remove “{{ item.field.label }}”</button>
      }
    </ng-template>
  `,
})
export class EditSectionView {
  readonly section = input.required<EditSection>();

  /** "02", "03"… (Identity is 01). */
  readonly number = input.required<string>();

  /** The form's `values` node: each field's node is under its key. */
  readonly values = input.required<FieldTree<Record<string, unknown>>>();

  /** The marks of each field, by key. */
  readonly marks = input.required<(key: string) => FieldMarks>();
  readonly status = input.required<SectionStatus>();

  /** The record's template, named in a record-only section's note. */
  readonly templateName = input.required<string>();

  /** Whether a field was added on this page (it can be taken off again before saving). */
  readonly removable = input<(key: string) => boolean>(() => false);

  /** A field added on this page is taken off again. */
  readonly removed = output<string>();

  /** The section's one field, when it is a block alone in the section (servers, contacts). */
  protected readonly alone = computed(() => {
    const items = this.section().items;
    return items.length === 1 && items[0]!.field.alone ? items[0]! : null;
  });

  protected readonly groups = computed<EditGroup[]>(() => {
    const groups: EditGroup[] = [];
    for (const item of this.section().items) {
      const last = groups.at(-1);
      if (item.layout === 'block') {
        groups.push({ kind: 'block', item });
      } else if (last?.kind === 'grid') {
        groups[groups.length - 1] = { kind: 'grid', items: [...last.items, item] };
      } else {
        groups.push({ kind: 'grid', items: [item] });
      }
    }

    return groups;
  });

  protected control(item: EditItem): FieldTree<unknown> {
    return (this.values() as unknown as Record<string, FieldTree<unknown>>)[item.field.key]!;
  }
}
