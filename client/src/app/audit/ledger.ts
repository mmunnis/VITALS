import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CopyButton } from '../shared/copy-button';
import { Icon } from '../shared/icon';
import { RowsDiff } from './rows-diff';
import type { LedgerRow, LedgerValue } from './save-detail-model';
import { ValueDiff } from './value-diff';

/**
 * The ledger (the samples' `.ledger`): a row per field, by its section and label, before and after with a copy button
 * each; long text, lists, tables and secrets across the full width. A save that created something lists what it was
 * created with. At phone width it stacks: the field, then before and after.
 */
@Component({
  selector: 'app-ledger',
  imports: [CopyButton, Icon, NgTemplateOutlet, RowsDiff, ValueDiff],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <table class="ledger">
      <caption class="sr-only">{{ caption() }}</caption>
      <colgroup><col class="c-field" /><col /><col class="c-arrow" /><col /></colgroup>
      <thead>
        @if (created()) {
          <tr><th scope="col">Field</th><th scope="col" colspan="3">Value when created</th></tr>
        } @else {
          <tr><th scope="col">Field</th><th scope="col">Before</th><th scope="col"><span class="sr-only">Changed to</span></th><th scope="col">After</th></tr>
        }
      </thead>
      <tbody>
        @for (row of rows(); track $index) {
          @switch (row.kind) {
            @case ('version') {
              <tr class="lw-head"><th scope="colgroup" colspan="4"><span class="lf"><span class="lf__path">Template</span><span class="lf__name">Version</span></span></th></tr>
              <tr class="lw-body">
                <td colspan="4">
                  <span class="tver"><span class="tver__k">{{ row.template }}</span><span class="tver__v"><span class="old">v{{ row.from }}</span><app-icon name="arrow" size="xs" /><span>v{{ row.to }}</span></span></span>
                </td>
              </tr>
            }
            @case ('short') {
              <tr>
                <th scope="row"><ng-container *ngTemplateOutlet="fieldName; context: { $implicit: row }" /></th>
                <td data-label="Before"><ng-container *ngTemplateOutlet="value; context: { $implicit: row.old, side: 'old', field: row }" /></td>
                <td class="c-arrow-cell" aria-hidden="true"><app-icon name="arrow" size="xs" /></td>
                <td data-label="After"><ng-container *ngTemplateOutlet="value; context: { $implicit: row.new, side: 'new', field: row }" /></td>
              </tr>
            }
            @case ('given') {
              <tr>
                <th scope="row"><ng-container *ngTemplateOutlet="fieldName; context: { $implicit: row }" /></th>
                <td data-label="Value" colspan="3"><ng-container *ngTemplateOutlet="value; context: { $implicit: row.value, side: 'given', field: row }" /></td>
              </tr>
            }
            @default {
              <tr class="lw-head"><th scope="colgroup" colspan="4"><ng-container *ngTemplateOutlet="fieldName; context: { $implicit: row }" /></th></tr>
              <tr class="lw-body">
                <td colspan="4">
                  @switch (row.kind) {
                    @case ('rich') {
                      <app-value-diff [before]="row.old" [after]="row.new" [html]="row.html" [label]="row.name[0]?.text ?? 'the text'" />
                    }
                    @case ('rows') {
                      <app-rows-diff [rows]="row.rows" [label]="row.name[0]?.text ?? 'rows'" />
                    }
                    @case ('sealed') {
                      <div class="sealedrow">
                        <span class="chg chg--{{ row.chip }}">{{ row.chipText }}</span>
                        <span class="sealed"><app-icon name="lock" size="xs" /><span aria-hidden="true">••••••••••••</span><span class="sr-only">Value not shown</span></span>
                        <span class="sealednote">{{ row.note }}</span>
                      </div>
                    }
                  }
                </td>
              </tr>
            }
          }
        }
      </tbody>
    </table>

    <ng-template #fieldName let-row>
      <span class="lf">
        @if (row.path) {
          <span class="lf__path">{{ row.path }}</span>
        }
        <span class="lf__name">
          @for (part of row.name; track $index) {
            @if (part.mono) {
              <span class="mono">{{ part.text }}</span>
            } @else {
              {{ part.text }}
            }
          }
        </span>
        @if (row.type) {
          <span class="lf__type">{{ row.type }}</span>
        }
      </span>
    </ng-template>

    <ng-template #value let-v let-side="side" let-field="field">
      @if (isAbsent(v)) {
        <span class="lv lv--none"><span class="lv__t">{{ v }}</span></span>
      } @else {
        @let value = asValue(v);
        <span class="lv" [class.lv--old]="side === 'old'" [class.lv--new]="side !== 'old'">
          <span class="lv__t wd" [class.mono]="value.mono">
            @if (value.ladder) {
              <span class="rlstep"><span class="rl" aria-hidden="true"><i [class.on]="value.ladder > 0">R</i><i [class.on]="value.ladder > 1">E</i><i [class.on]="value.ladder > 2">A</i></span>{{ value.text }}</span>
            } @else if (value.html) {
              <span class="rte" [innerHTML]="value.html"></span>
            } @else if (value.pieces) {
              <!-- On one line: spaces between the pieces would read as spaces in the text. -->
              <span>@for (piece of value.pieces; track $index) {@switch (piece.kind) {@case ('del') {<del>{{ piece.text }}</del>}@case ('add') {<ins>{{ piece.text }}</ins>}@default {<span>{{ piece.text }}</span>}}}</span>
            } @else {
              {{ value.shown ?? value.text }}
            }
            @if (value.sub) {
              <span class="lv__sub">{{ value.sub }}</span>
            }
          </span>
          <app-copy-button [value]="value.text" [label]="nameOf(field) + (side === 'old' ? ' before' : side === 'new' ? ' after' : '')" />
        </span>
      }
    </ng-template>
  `,
  styles: `
    .ledger { width: 100%; border-collapse: separate; border-spacing: 0; table-layout: fixed; background: var(--c-raised); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); font-size: var(--fs-md); }
    .c-field { width: var(--led-field); }
    .c-arrow { width: var(--led-arrow); }
    thead th { padding: var(--s-2) var(--s-3); text-align: left; white-space: nowrap; font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); border-bottom: var(--line) solid var(--c-hairline); }
    tbody th, tbody td { padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); vertical-align: top; text-align: left; font-weight: 400; }
    tbody tr:last-child > * { border-bottom: 0; }
    .c-arrow-cell { padding-left: 0; padding-right: 0; text-align: center; color: var(--c-steel); }
    tr.lw-head > th { border-bottom: 0; padding-bottom: var(--s-1); }
    tr.lw-head .lf { flex-direction: row; flex-wrap: wrap; align-items: baseline; gap: var(--s-0) var(--s-2); }
    tr.lw-head .lf__path::after { content: " ›"; }
    tr.lw-body > td { padding-top: var(--s-2); }
    .lf { display: flex; flex-direction: column; gap: var(--s-0); min-width: 0; }
    .lf__path { font: 600 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    .lf__name { font-weight: 600; overflow-wrap: anywhere; }
    .mono { font-size: var(--fs-mono); }
    .lf__type { font-size: var(--fs-xs); color: var(--c-steel); }
    .lv { display: flex; align-items: flex-start; gap: var(--s-1); min-width: 0; }
    .lv__t { min-width: 0; overflow-wrap: anywhere; padding-top: var(--s-0); }
    .lv--old .lv__t { color: var(--c-steel); }
    .lv--new .lv__t { color: var(--c-ink); font-weight: 600; }
    .lv--none .lv__t { color: var(--c-steel); font-style: italic; }
    .lv__sub { display: block; font-size: var(--fs-xs); color: var(--c-steel); font-weight: 400; }
    .wd ins { text-decoration: underline var(--line-2) var(--c-go); text-underline-offset: 3px; background: var(--c-go-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .wd del { text-decoration: line-through var(--line-2) var(--c-red); background: var(--c-red-soft); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .rlstep { display: inline-flex; align-items: center; gap: var(--s-2); font-weight: 600; }
    .sealedrow { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-2) var(--s-3); }
    .sealed { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h-sm); padding: 0 var(--s-3); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-code-bg); font: 500 var(--fs-mono)/1 var(--f-mono); letter-spacing: 0.08em; }
    .sealednote { flex: 1 1 260px; font-size: var(--fs-sm); color: var(--c-steel); max-width: var(--prose-w); }
    .chg { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .chg::before { content: ""; width: var(--s-2); height: var(--s-2); flex: none; background: var(--c-amber); }
    .chg--add::before { background: var(--c-go); }
    .chg--del::before { background: var(--c-red); }
    .tver { display: inline-flex; align-items: stretch; border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-1); overflow: hidden; }
    .tver__k { display: flex; align-items: center; padding: 0 var(--s-2); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; }
    .tver__v { display: inline-flex; align-items: center; gap: var(--s-2); padding: var(--s-1) var(--s-3); background: var(--c-raised); font: 700 var(--fs-xl)/1 var(--f-label); }
    .tver__v .old { color: var(--c-steel); }
    @media (max-width: 760px) {
      .ledger, tbody, tr, th, td { display: block; width: 100%; }
      colgroup, thead, .c-arrow-cell { display: none; }
      tbody tr { padding: var(--s-3); border-bottom: var(--line) solid var(--c-hairline); }
      tbody th, tbody td { padding: 0; border: 0 !important; }
      tbody th { margin-bottom: var(--s-2); }
      td[data-label] { display: grid; grid-template-columns: var(--s-9) minmax(0, 1fr); gap: var(--s-2); padding: var(--s-1) 0; }
      td[data-label]::before { content: attr(data-label); font: 600 var(--fs-2xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    }
  `,
})
export class Ledger {
  readonly rows = input.required<readonly LedgerRow[]>();
  readonly created = input(false);
  readonly caption = input('');
  readonly log = input(false);

  protected isAbsent(value: LedgerValue | string): value is string {
    return typeof value === 'string';
  }

  protected asValue(value: LedgerValue | string): LedgerValue {
    return typeof value === 'string' ? { text: value } : value;
  }

  protected nameOf(row: { readonly name?: readonly { readonly text: string }[] }): string {
    return (row.name ?? []).map((p) => p.text).join('');
  }
}
