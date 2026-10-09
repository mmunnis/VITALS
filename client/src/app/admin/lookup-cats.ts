import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LookupsService } from '../shared/lookups.service';
import { LOOKUP_LISTS, plural } from './lookups-words';

/**
 * The Lookups page's four lists as plates (the lookups sample): each with its name, how many values it has and what
 * they are for. The open list is dark, with the amber bar under it.
 */
@Component({
  selector: 'app-lookup-cats',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav class="lkcats" aria-label="Lookup lists">
      @for (list of lists; track list.slug) {
        <a class="lkcat" [routerLink]="['/admin/lookups', list.slug]" [attr.aria-current]="list.slug === current() ? 'page' : null">
          <span class="lkcat__name">{{ list.name }}</span>
          <span class="lkcat__n">{{ count(list.category) }}</span>
          <span class="lkcat__d">{{ list.about }}</span>
        </a>
      }
    </nav>
  `,
  styles: `
    .lkcats { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: var(--s-2); }
    .lkcat { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: var(--s-0) var(--s-3); align-items: start; padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-steel); border-radius: var(--r-2); background: var(--c-raised); color: var(--c-ink); text-decoration: none; }
    .lkcat:hover { border-color: var(--c-ink); color: var(--c-ink); }
    .lkcat__name { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .lkcat__n { font: 500 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .lkcat__d { grid-column: 1 / -1; font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .lkcat[aria-current='page'] { background: var(--c-block); border-color: var(--c-block); color: var(--c-on-block); }
    .lkcat[aria-current='page'] .lkcat__n, .lkcat[aria-current='page'] .lkcat__d { color: var(--c-on-block-dim); }
    .lkcat[aria-current='page']::after { content: ''; position: absolute; left: var(--s-4); right: var(--s-4); bottom: calc(-1 * var(--s-2) - var(--line)); height: var(--line-3); background: var(--c-amber); }
    .lkcat:focus-visible { outline-offset: var(--line-2); }
    @media (max-width: 1180px) { .lkcats { grid-template-columns: repeat(2, minmax(0, 1fr)); } .lkcat[aria-current='page']::after { display: none; } }
    @media (max-width: 520px) { .lkcats { gap: var(--s-1); } .lkcat { grid-template-columns: minmax(0, 1fr); padding: var(--s-2) var(--s-3); } .lkcat__d { display: none; } .lkcat__name { font-size: var(--fs-md); } }
    @media (forced-colors: active) { .lkcat[aria-current='page'] { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); } }
  `,
})
export class LookupCats {
  private readonly lookups = inject(LookupsService);

  /** The open list's address name. */
  readonly current = input.required<string>();

  protected readonly lists = LOOKUP_LISTS;

  /** "4 values", once the list is read. */
  protected count(category: (typeof LOOKUP_LISTS)[number]['category']): string {
    const n = this.lookups.values(category).length;
    return n > 0 ? plural(n, ['value', 'values']) : '';
  }
}
