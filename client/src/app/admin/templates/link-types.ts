import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import type { PlacedProblem, Settings } from './draft-model';
import { problemUnder } from './settings-words';

/**
 * The link types a "Link to a system" field allows (its `linkTypes` setting, the admin screens spec 4.6, choice 3): a
 * tick for each on the Link types list, saying how the other record reads it. Only the ones ticked are offered on the
 * edit page. A field without the setting allows every one, including those added later.
 */
@Component({
  selector: 'app-link-types',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="ltypes" [attr.aria-describedby]="problem() ? 'p-lt-err' : null">
      <legend class="flabel">Link types it allows</legend>
      @for (t of types(); track t.code; let i = $index) {
        <label class="ltype check">
          <input type="checkbox" [id]="'p-lt-' + i" [checked]="allows(t.code)" (change)="toggle(t.code)" />
          <span><span>{{ t.label }}</span><small>{{ t.inverse ? 'The other record shows “' + t.inverse + '”.' : 'Not on the Link types list.' }}</small></span>
        </label>
      }
    </fieldset>
    @if (problem(); as p) {
      <p class="ferror" id="p-lt-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
    }
    <p class="help">
      @if (everything()) {
        Every link type is allowed, including ones added to <a routerLink="/admin/lookups/link-types">Lookups › Link types</a> later. Untick the ones this field shouldn’t offer.
      } @else {
        Only these are offered on the edit page. The list comes from <a routerLink="/admin/lookups/link-types">Lookups › Link types</a>; a link type added there isn’t allowed here until you tick it.
      }
    </p>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); }
    .ltypes { display: flex; flex-direction: column; gap: var(--s-1); border: 0; padding: 0; margin: 0; min-width: 0; }
    .ltypes > legend { padding: 0; margin-bottom: var(--s-1); float: left; width: 100%; }
    .ltype { padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); }
    .ltype:has(input:checked) { border-color: var(--c-link); background: var(--c-link-soft); }
    .check small, .help { font-size: var(--fs-xs); }
  `,
})
export class LinkTypes {
  private readonly lookups = inject(LookupsService);

  /** The link's settings (or a list of links' item settings). */
  readonly settings = input<Settings | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  /** The setting as it is: the codes allowed, or null for every one. */
  private readonly allowed = computed(() => {
    const value = this.settings()?.['linkTypes'];
    return Array.isArray(value) ? value.filter((c): c is string => typeof c === 'string') : null;
  });

  protected readonly everything = computed(() => this.allowed() === null);

  /** The active link types, and any the field allows that the list no longer offers (so they can be unticked). */
  protected readonly types = computed(() => {
    const listed = this.lookups.values('LinkType');
    const allowed = this.allowed() ?? [];
    return [
      ...listed.filter((t) => t.isActive || allowed.some((a) => a.toLowerCase() === t.code.toLowerCase())).map((t) => ({ code: t.code, label: t.label, inverse: t.inverseLabel })),
      ...allowed.filter((a) => !listed.some((t) => t.code.toLowerCase() === a.toLowerCase())).map((a) => ({ code: a, label: a, inverse: null })),
    ];
  });

  protected readonly problem = computed(() => problemUnder(this.problems(), 'settings.linkTypes', 'settings.itemSettings.linkTypes'));

  protected allows(code: string): boolean {
    const allowed = this.allowed();
    return allowed === null || allowed.some((a) => a.toLowerCase() === code.toLowerCase());
  }

  protected toggle(code: string): void {
    const codes = this.types().map((t) => t.code).filter((c) => (c.toLowerCase() === code.toLowerCase() ? !this.allows(c) : this.allows(c)));
    this.changed.emit({ ...(this.settings() ?? {}), linkTypes: codes });
  }
}
