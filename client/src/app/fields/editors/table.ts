import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { newId } from '../drafts';
import { FieldEditor } from '../field-editor';
import { FIELD_TYPE_REGISTRY, entryOf, isKnownType } from '../field-type';
import { columnsOf } from '../types/table';
import { FieldErrorsView, FieldMarksView, part } from './editor-base';
import { ItemActions, ItemsEditorBase, addItem } from './items';
import { UnknownEditor } from './unknown';

/**
 * A table: rows of typed cells, each cell edited by its column's editor, rows added, moved and removed as in the
 * sample's server table. A table with a column this version doesn't know is kept as it is.
 */
@Component({
  selector: 'app-table-editor',
  imports: [FieldEditor, FieldErrorsView, FieldMarksView, Icon, ItemActions, UnknownEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!editable()) {
      <app-unknown-editor [field]="field()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />
    } @else {
      <div class="subfield" [class.is-local]="marks()?.local">
        @if (!ariaLabel() && !field().alone) {
          <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
        }
        @if (nodes().length === 0) {
          <div class="emptybox">
            <span>No rows yet.</span>
            <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add row</button>
          </div>
        } @else {
          <table class="etable">
            <caption class="sr-only">{{ ariaLabel() ?? field().label }}</caption>
            <thead>
              <tr>
                @for (column of columns(); track column.key) {
                  <th scope="col">{{ column.label }}</th>
                }
                <th class="col-act" scope="col"><span class="sr-only">Order and remove</span></th>
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.key; let i = $index) {
                @let node = row.node;
                <tr [id]="id + '-' + i">
                  @for (column of columns(); track column.key) {
                    <td [attr.data-label]="column.label">
                      <app-field-editor [field]="column" [control]="cell(node, column.key)" [ariaLabel]="column.label + ', row ' + (i + 1)" />
                    </td>
                  }
                  <td class="col-act">
                    <app-item-actions [index]="i" [count]="nodes().length" [what]="'row ' + (i + 1)" [bin]="true" (moved)="move(i, $event)" (removed)="remove(i)" />
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add row</button></div>
        }
        @if (field().help && !ariaLabel()) {
          <p class="help">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class TableEditor extends ItemsEditorBase {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  protected readonly itemType = 'table';
  protected readonly firstPart = '';
  protected readonly columns = computed(() => columnsOf(this.field()));
  protected readonly editable = computed(() => this.columns().length > 0 && this.columns().every((column) => isKnownType(this.registry, column.type)));

  protected cell(node: FieldTree<unknown>, key: string): FieldTree<unknown> {
    return part(node, key)!;
  }

  /** Adds an empty row, with an id and every column's cell, and puts focus in its first cell. */
  protected override add(): void {
    const row: Record<string, unknown> = { id: newId() };
    for (const column of this.columns()) {
      row[column.key] = entryOf(this.registry, column.type).toDraft(null, column, this.registry);
    }

    addItem(this.control(), row);
    this.focusLater(`#${this.id}-${this.nodes().length - 1} :is(input, select, textarea)`);
  }
}
