import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CopyButton } from '../shared/copy-button';
import type { RowsChange } from './save-detail-model';

/**
 * A list or a table (the audit history spec, 3.1): the rows added, changed and removed, each marked at its left edge and
 * by a word, the changed cells before and after, a copy button per row; then the rows that didn't change, by name.
 */
@Component({
  selector: 'app-rows-diff',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = rows();
    <table class="tdiff">
      <caption class="sr-only">{{ label() }}: the rows added, changed and removed</caption>
      <thead>
        <tr>
          <th scope="col">Change</th>
          @for (column of r.columns; track column.key) {
            <th scope="col">{{ column.label }}</th>
          }
          <th scope="col"><span class="sr-only">Copy</span></th>
        </tr>
      </thead>
      <tbody>
        @for (line of r.lines; track $index) {
          <tr [class]="'is-' + line.change">
            <td><span class="chg chg--{{ line.change === 'chg' ? 'mod' : line.change }}">{{ line.change === 'add' ? 'Added' : line.change === 'del' ? 'Removed' : 'Changed' }}</span></td>
            @for (cell of line.cells; track $index; let i = $index) {
              <td [attr.data-label]="r.columns[i]?.label">
                @if (cell.old !== undefined) {
                  <span class="cellchg wd"><del [class.mono]="cell.mono">{{ cell.old || '—' }}</del><ins [class.mono]="cell.mono">{{ cell.text || '—' }}</ins></span>
                } @else {
                  <span [class.mono]="cell.mono" [class.same]="cell.same">{{ cell.text }}</span>
                }
              </td>
            }
            <td><app-copy-button [value]="line.copy" [label]="'this row of ' + label()" /></td>
          </tr>
        }
      </tbody>
    </table>
    @if (r.unchanged.length > 0) {
      <p class="tdiff__more">{{ r.unchanged.length === 1 ? '1 ' + r.noun : r.unchanged.length + ' ' + r.nouns }} unchanged: {{ unchanged() }}.</p>
    }
  `,
  styles: `
    .tdiff { width: 100%; border-collapse: collapse; font-size: var(--fs-sm); }
    th { padding: 0 var(--s-2) var(--s-2); text-align: left; white-space: nowrap; font: 600 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    td { padding: var(--s-2); border-top: var(--line) solid var(--c-hairline); vertical-align: top; }
    td:first-child { width: 1%; white-space: nowrap; padding-left: var(--s-3); }
    td:last-child { width: 1%; padding-right: 0; }
    tr.is-add td:first-child { box-shadow: inset var(--line-3) 0 0 var(--c-go); }
    tr.is-del td:first-child { box-shadow: inset var(--line-3) 0 0 var(--c-red); }
    tr.is-chg td:first-child { box-shadow: inset var(--line-3) 0 0 var(--c-amber); }
    tr.is-del td:not(:first-child):not(:last-child) > span { color: var(--c-steel); text-decoration: line-through var(--c-red); }
    .mono { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); overflow-wrap: anywhere; word-break: break-all; }
    .cellchg { display: flex; flex-direction: column; align-items: flex-start; gap: var(--s-0); }
    .wd ins { text-decoration: underline var(--line-2) var(--c-go); background: var(--c-go-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .wd del { text-decoration: line-through var(--line-2) var(--c-red); background: var(--c-red-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .same { color: var(--c-steel); }
    .chg { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .chg::before { content: ""; width: var(--s-2); height: var(--s-2); flex: none; background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .chg--add::before { background: var(--c-go); border-color: var(--c-go); }
    .chg--del::before { background: var(--c-red); border-color: var(--c-red); }
    .tdiff__more { margin-top: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    @media (max-width: 760px) {
      .tdiff, tbody, tr, td { display: block; width: 100% !important; }
      thead { display: none; }
      tr { position: relative; padding: var(--s-2) var(--s-3); border-top: var(--line) solid var(--c-hairline); }
      td, td:first-child { padding: var(--s-0) 0; border: 0; box-shadow: none !important; white-space: normal; }
      td[data-label] { display: grid; grid-template-columns: var(--s-9) minmax(0, 1fr); gap: var(--s-2); }
      td[data-label]::before { content: attr(data-label); font: 600 var(--fs-2xs)/1.8 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
      td:last-child { position: absolute; top: var(--s-1); right: 0; width: auto !important; }
    }
    @media (forced-colors: active) { .chg::before { forced-color-adjust: none; background: CanvasText; } tr td:first-child { border-left: var(--line-3) solid CanvasText; } }
  `,
})
export class RowsDiff {
  readonly rows = input.required<RowsChange>();

  /** The field's label, for the table's caption and the copy buttons. */
  readonly label = input('the list');

  /** The unchanged rows by name: all of them up to six, then five and how many more. */
  protected unchanged(): string {
    const names = this.rows().unchanged;
    if (names.length > 6) {
      return `${names.slice(0, 5).join(', ')} and ${names.length - 5} more`;
    }

    return names.length === 1 ? names[0]! : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
  }
}
