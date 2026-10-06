import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { type FieldTree, FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { member } from '../values';
import { FieldErrorsView, FieldMarksView } from './editor-base';
import { ItemActions, ItemsEditorBase } from './items';

/** The columns of the server table, with the classes the sample sizes them by. */
const COLUMNS = [
  { key: 'host', css: 'col-host', mono: true },
  { key: 'ips', css: 'col-ip', mono: true },
  { key: 'role', css: 'col-role', mono: false },
  { key: 'url', css: 'col-url', mono: true },
] as const;

/**
 * Servers, as the sample's editable table: environment, host name, IP addresses (several separated by commas), role and
 * URL on one row, moved with the arrows. A server's notes open under its row. A single server field is one row.
 */
@Component({
  selector: 'app-server-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon, ItemActions, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="subfield" [class.is-local]="marks()?.local">
      @if (!ariaLabel() && !field().alone) {
        <div class="subfield__k"><span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span></div>
      }
      @if (nodes().length === 0) {
        <div class="emptybox">
          <span>No servers yet. Add the production servers first; the on-call panel shows the first production URL.</span>
          <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add server</button>
        </div>
      } @else {
        <table class="etable">
          <caption class="sr-only">{{ ariaLabel() ?? field().label }}</caption>
          <thead>
            <tr>
              <th class="col-env" scope="col">{{ labelOf('environment') }}</th>
              <th class="col-host" scope="col">{{ labelOf('host') }} <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></th>
              <th class="col-ip" scope="col">{{ labelOf('ips') }}</th>
              <th scope="col">{{ labelOf('role') }}</th>
              <th scope="col">{{ labelOf('url') }}</th>
              <th class="col-act" scope="col"><span class="sr-only">Notes, order and remove</span></th>
            </tr>
          </thead>
          @for (row of rows(); track row.key; let i = $index) {
            @let node = row.node;
            <tbody>
              <tr [id]="id + '-' + i">
                <td class="col-env" [attr.data-label]="labelOf('environment')">
                  <span class="select select--block">
                    <select [formField]="text(node, 'environment')" [attr.aria-label]="labelOf('environment') + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, 'environment').length > 0 || null" [id]="inputId(i, 'environment')" [attr.aria-describedby]="partErrors(node, 'environment').length > 0 ? inputId(i, 'environment') + '-err' : null">
                      <option value="">—</option>
                      @for (environment of environments(node); track environment.code) {
                        <option [value]="environment.code">{{ environment.label }}</option>
                      }
                    </select>
                    <app-icon name="down" size="xs" />
                  </span>
                  <app-field-errors [for]="inputId(i, 'environment') + '-err'" [errors]="partErrors(node, 'environment')" />
                </td>
                @for (column of columns; track column.key) {
                  <td [class]="column.css" [attr.data-label]="labelOf(column.key)">
                    <input class="input" [class.mono]="column.mono" [id]="inputId(i, column.key)" [formField]="text(node, column.key)" [attr.aria-label]="labelOf(column.key) + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, column.key).length > 0 || null" [attr.aria-describedby]="partErrors(node, column.key).length > 0 ? inputId(i, column.key) + '-err' : null" autocomplete="off" />
                    <app-field-errors [for]="inputId(i, column.key) + '-err'" [errors]="partErrors(node, column.key)" />
                  </td>
                }
                <td class="col-act">
                  @if (isList()) {
                    <app-item-actions [index]="i" [count]="nodes().length" [what]="'row ' + (i + 1)" [bin]="true" (moved)="move(i, $event)" (removed)="remove(i)">
                      <ng-container *ngTemplateOutlet="notesButton; context: { $implicit: node, i }" />
                    </app-item-actions>
                  } @else {
                    <ng-container *ngTemplateOutlet="notesButton; context: { $implicit: node, i }" />
                  }
                </td>
              </tr>
              @if (notesShown(node)) {
                <tr class="etable__notes">
                  <td colspan="6" [attr.data-label]="labelOf('notes')">
                    <textarea class="textarea" rows="2" [id]="inputId(i, 'notes')" [formField]="text(node, 'notes')" [attr.aria-label]="labelOf('notes') + ', row ' + (i + 1)" [attr.aria-invalid]="partErrors(node, 'notes').length > 0 || null" [attr.aria-describedby]="partErrors(node, 'notes').length > 0 ? inputId(i, 'notes') + '-err' : null"></textarea>
                    <app-field-errors [for]="inputId(i, 'notes') + '-err'" [errors]="partErrors(node, 'notes')" />
                  </td>
                </tr>
              }
            </tbody>
          }
        </table>
        @if (isList()) {
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add server</button></div>
        }
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>

    <ng-template #notesButton let-node let-i="i">
      <button class="btn btn--icon btn--quiet" type="button" [attr.aria-label]="labelOf('notes') + ', row ' + (i + 1)" [attr.aria-expanded]="notesShown(node)" [attr.aria-controls]="notesShown(node) ? inputId(i, 'notes') : null" (click)="toggleNotes(node, i)">
        <app-icon name="edit" />
      </button>
    </ng-template>
  `,
})
export class ServerEditor extends ItemsEditorBase {
  private readonly lookups = inject(LookupsService);

  protected readonly itemType = 'server';
  protected readonly firstPart = 'host';
  protected readonly columns = COLUMNS;
  private readonly openNotes = signal<ReadonlySet<FieldTree<unknown>>>(new Set());

  /** The active environments to choose from, and the server's own even if it has been retired since. */
  protected environments(node: FieldTree<unknown>): readonly { readonly code: string; readonly label: string }[] {
    const current = member(node().value(), 'environment');
    const offered = this.lookups.values('Environment').filter((environment) => environment.isActive || environment.code === current);
    return current && !offered.some((environment) => environment.code === current) ? [...offered, { code: current, label: current }] : offered;
  }

  protected notesShown(node: FieldTree<unknown>): boolean {
    return this.openNotes().has(node) || member(node().value(), 'notes') !== null || this.partErrors(node, 'notes').length > 0;
  }

  protected toggleNotes(node: FieldTree<unknown>, index: number): void {
    const open = !this.openNotes().has(node);
    this.openNotes.update((nodes) => {
      const next = new Set(nodes);
      if (open) {
        next.add(node);
      } else {
        next.delete(node);
      }

      return next;
    });
    if (open) {
      this.focusLater(`#${this.inputId(index, 'notes')}`);
    }
  }
}
