import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { PlacedProblem, Settings } from './draft-model';
import { DEFAULT_SERVER_COLUMNS, SERVER_COLUMNS } from './field-kinds';
import { problemUnder } from './settings-words';

/**
 * Which parts of a server a list of servers shows, in order (a server's `columns` setting, the multi-server spec): a
 * tick for each, Move up and Move down for the ones shown; the host always shown, first. Then how the servers table
 * reads, the columns this draft adds marked.
 */
@Component({
  selector: 'app-server-columns',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="scolset">
      <legend class="flabel">Columns its servers show</legend>
      <ol class="scols">
        @for (c of order(); track c.key) {
          @let on = shown().includes(c.key);
          @let i = shown().indexOf(c.key);
          <li [class.is-off]="!on">
            <label class="check">
              <input type="checkbox" [id]="'p-sc-' + c.key" [checked]="on" [disabled]="c.key === 'host'" (change)="toggle(c.key)" />
              <span><span>{{ c.name }}</span><small>{{ c.hint }}</small></span>
            </label>
            @if (c.key === 'host') {
              <span class="lockcol"><app-icon name="lock" size="xs" />Always first</span>
            } @else if (on) {
              <span class="mv">
                <button class="btn btn--sm btn--icon" type="button" [attr.aria-label]="'Move ' + c.name + ' earlier'" [disabled]="i <= 1" (click)="move(c.key, -1)"><app-icon name="up" size="xs" /></button>
                <button class="btn btn--sm btn--icon" type="button" [attr.aria-label]="'Move ' + c.name + ' later'" [disabled]="i === shown().length - 1" (click)="move(c.key, 1)"><app-icon name="dn" size="xs" /></button>
              </span>
            }
          </li>
        }
      </ol>
    </fieldset>
    @if (problem(); as p) {
      <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
    }
    <div class="field">
      <span class="flabel" id="p-colpv-l">The servers table reads</span>
      <div class="colpv" role="list" aria-labelledby="p-colpv-l">
        @for (key of shown(); track key) {
          <span role="listitem" [class.is-new]="!was().includes(key)" [attr.title]="!was().includes(key) ? 'Added in this draft' : null">{{ name(key) }}</span>
        }
      </div>
      <p class="help">Values already stored for a hidden column stay on the record; they show again if you turn the column back on.</p>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .scolset { border: 0; padding: 0; margin: 0; min-width: 0; }
    .scolset > legend { padding: 0; margin-bottom: var(--s-1); }
    .scols { display: flex; flex-direction: column; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .scols li { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-2); align-items: center; padding: var(--s-1) var(--s-1) var(--s-1) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); }
    .scols li:last-child { border-bottom: 0; }
    .scols li.is-off { background: var(--c-panel); }
    .scols li.is-off .check > span > span:first-child { color: var(--c-steel); }
    .scols .check { align-items: center; min-height: var(--control-h-sm); }
    .scols .check small { display: inline; margin-left: var(--s-1); font-size: var(--fs-xs); }
    .lockcol { display: inline-flex; align-items: center; gap: var(--s-1); padding-right: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .mv { display: inline-flex; gap: var(--s-0); }
    .mv .btn { border-color: var(--c-hairline-strong); }
    .mv .btn[disabled] { opacity: 0.35; }
    .colpv { display: flex; flex-wrap: wrap; border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; }
    .colpv span { padding: var(--s-1) var(--s-2); border-right: var(--line) solid var(--c-hairline); font: 600 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    .colpv span.is-new { background: var(--c-amber-soft); color: var(--c-ink); }
    .colpv span:last-child { border-right: 0; }
    .help { font-size: var(--fs-xs); }
    @media (forced-colors: active) { .colpv span.is-new { outline: var(--line) solid; } }
  `,
})
export class ServerColumns {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** The server items' settings (`itemSettings`), or a server field's own. */
  readonly settings = input<Settings | null>(null);
  /** The columns the version the draft started from shows (a column it didn't is marked); null for a new field. */
  readonly before = input<readonly string[] | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly shown = computed(() => {
    const columns = this.settings()?.['columns'];
    return Array.isArray(columns) && columns.length > 0 ? columns.filter((c): c is string => typeof c === 'string') : [...DEFAULT_SERVER_COLUMNS];
  });

  protected readonly order = computed(() => [
    ...this.shown().map((key) => SERVER_COLUMNS.find((c) => c.key === key)).filter((c) => !!c),
    ...SERVER_COLUMNS.filter((c) => !this.shown().includes(c.key)),
  ]);

  protected readonly was = computed(() => this.before() ?? this.shown());
  protected readonly problem = computed(() => problemUnder(this.problems(), 'settings.itemSettings.columns', 'settings.columns'));

  protected name(key: string): string {
    return SERVER_COLUMNS.find((c) => c.key === key)?.name ?? key;
  }

  protected toggle(key: string): void {
    const shown = this.shown();
    this.emit(shown.includes(key) ? shown.filter((c) => c !== key) : [...shown, key]);
  }

  protected move(key: string, by: -1 | 1): void {
    const shown = [...this.shown()];
    const from = shown.indexOf(key);
    const to = from + by;
    if (to < 1 || to >= shown.length) {
      return;
    }

    shown.splice(to, 0, ...shown.splice(from, 1));
    this.emit(shown);
    const name = this.name(key);
    afterNextRender(
      () => {
        const buttons = [...this.host.nativeElement.querySelectorAll<HTMLButtonElement>(`[aria-label="Move ${name} ${by < 0 ? 'earlier' : 'later'}"], [aria-label="Move ${name} ${by < 0 ? 'later' : 'earlier'}"]`)];
        buttons.find((b) => !b.disabled)?.focus();
      },
      { injector: this.injector },
    );
  }

  private emit(columns: string[]): void {
    this.changed.emit({ ...(this.settings() ?? {}), columns });
  }
}
