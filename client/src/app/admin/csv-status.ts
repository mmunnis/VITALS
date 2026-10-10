import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../shared/icon';

/** Where a CSV download is: being prepared, downloaded (as a file of some rows), or broken off. */
export type CsvState = { readonly kind: 'preparing' } | { readonly kind: 'done'; readonly fileName: string; readonly rows: number } | { readonly kind: 'failed' };

/**
 * What the Audit log's Download CSV is doing (the audit-log sample's `.dl`, choice 10): preparing (with Cancel),
 * downloaded, or didn't download, thrown away rather than saved half-finished (with Try again).
 */
@Component({
  selector: 'app-csv-status',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let s = state();
    @switch (s.kind) {
      @case ('preparing') {
        <div class="dl is-busy">
          <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>
          <strong>Preparing the CSV: {{ what() }}</strong>
          <p>{{ saves().toLocaleString('en-US') }} {{ saves() === 1 ? 'save' : 'saves' }}, about {{ rows().toLocaleString('en-US') }} rows: one per changed field, with when, who, area, action, what, field, old and new. Secrets stay redacted. It downloads by itself when it’s ready; you can keep using the log.</p>
          <span class="actions"><button class="btn btn--sm" type="button" (click)="stopped.emit()">Cancel</button></span>
        </div>
      }
      @case ('done') {
        @if (s.kind === 'done') {
          <div class="dl is-ok">
            <app-icon name="check" size="md" />
            <strong>Downloaded <span class="mono">{{ s.fileName }}</span></strong>
            <p>{{ s.rows.toLocaleString('en-US') }} {{ s.rows === 1 ? 'row' : 'rows' }} from {{ saves().toLocaleString('en-US') }} {{ saves() === 1 ? 'save' : 'saves' }} ({{ what() }}). The download is in this log too, under Exports, with these filters.</p>
            <span class="actions"><button class="btn btn--sm btn--quiet" type="button" (click)="dismiss.emit()">Dismiss</button></span>
          </div>
        }
      }
      @case ('failed') {
        <div class="dl is-warn">
          <app-icon name="alert" size="md" />
          <strong>The CSV didn’t download</strong>
          <p>The connection to VITALS dropped before the file was complete, so it was thrown away rather than saved half-finished. Nothing was logged as an Export.</p>
          <span class="actions"><button class="btn btn--sm" type="button" (click)="retry.emit()"><app-icon name="retry" size="xs" />Try again</button><button class="btn btn--sm btn--quiet" type="button" (click)="dismiss.emit()">Dismiss</button></span>
        </div>
      }
    }
  `,
  styles: `
    .dl { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-4); align-items: center; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left-width: var(--s-1); border-radius: var(--r-1); background: var(--c-raised); font-size: var(--fs-sm); }
    .dl > app-icon, .dl > .spin { grid-row: 1 / span 2; }
    .dl strong { font-size: var(--fs-md); }
    .dl p { color: var(--c-steel); }
    .dl .actions { grid-row: 1 / span 2; grid-column: 3; }
    .dl.is-busy { border-left-color: var(--c-link); }
    .dl.is-busy > .spin { color: var(--c-link); }
    .dl.is-ok { border-color: var(--c-go); background: var(--c-go-soft); }
    .dl.is-ok > app-icon { color: var(--c-go); }
    .dl.is-warn { border-color: var(--c-amber-line); background: var(--c-amber-soft); }
    .mono { font: 500 var(--fs-mono-sm)/1.3 var(--f-mono); }
    @media (max-width: 760px) { .dl { grid-template-columns: auto minmax(0, 1fr); } .dl .actions { grid-row: auto; grid-column: 1 / -1; } }
    @media (forced-colors: active) { .dl { border: var(--line-2) solid CanvasText; } }
  `,
})
export class CsvStatus {
  readonly state = input.required<CsvState>();
  /** "everything", or the filters in words. */
  readonly what = input.required<string>();
  readonly saves = input.required<number>();
  readonly rows = input.required<number>();

  readonly stopped = output();
  readonly retry = output();
  readonly dismiss = output();
}
