import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output } from '@angular/core';
import { Icon } from '../shared/icon';
import { type Noun, PANEL_SIZES, pageItems, position } from './dashboard-view';

/**
 * A dashboard panel's foot (the sample's `.pfoot`): how many rows and which, the pages when there is more than one, and
 * rows per page ("Show"). Once the page asked for is shown (its rows come from the API), the focus stays on Previous or
 * Next while it can still be used, else goes to the page now shown.
 */
@Component({
  selector: 'app-panel-foot',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pfoot">
      <span class="pfoot__pos" aria-live="polite">{{ where() }}</span>
      <span class="pfoot__end">
        @if (pages() > 1) {
          <span class="pager" role="group" [attr.aria-label]="'Pages of ' + noun().many">
            <button class="btn btn--sm" type="button" aria-label="Previous page" [disabled]="page() === 1" (click)="go(page() - 1, 'Previous page')">
              <app-icon name="chevl" size="xs" />
            </button>
            @for (item of items(); track $index) {
              @if (item === null) {
                <span class="pager__gap" aria-hidden="true">…</span>
              } @else {
                <button class="btn btn--sm" type="button" [attr.aria-label]="'Page ' + item" [attr.aria-current]="item === page() ? 'page' : null" (click)="go(item)">{{ item }}</button>
              }
            }
            <button class="btn btn--sm" type="button" aria-label="Next page" [disabled]="page() >= pages()" (click)="go(page() + 1, 'Next page')">
              <app-icon name="chev" size="xs" />
            </button>
          </span>
        }
        <label class="rpp">Show
          <span class="select select--sm">
            <select [attr.aria-label]="perPage()" (change)="changeSize($event)">
              @for (size of sizes(); track size) {
                <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
        </label>
      </span>
    </div>
  `,
  styles: `
    .pfoot {
      display: flex; align-items: center; justify-content: space-between; gap: var(--s-2) var(--s-3); flex-wrap: wrap;
      padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline);
      background: var(--c-panel); color: var(--c-steel); font-size: var(--fs-sm); border-radius: 0 0 var(--r-2) var(--r-2);
    }
    .pfoot__pos { font-variant-numeric: tabular-nums; }
    .pfoot__end { display: inline-flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }
    .pager { display: inline-flex; align-items: center; gap: var(--s-1); }
    .pager .btn--sm { min-width: var(--control-h-sm); padding: 0 var(--s-1); }
    .pager__gap { padding: 0 var(--s-1); }
    @media (max-width: 520px) { .pfoot { flex-direction: column; align-items: flex-start; } }
  `,
})
export class PanelFoot {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly total = input.required<number>();
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly noun = input.required<Noun>();

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
  protected readonly items = computed(() => pageItems(this.page(), this.pages()));
  protected readonly where = computed(() => position(this.total(), this.page(), this.pageSize(), this.noun()));
  protected readonly sizes = computed(() => [...new Set([...PANEL_SIZES, this.pageSize()])].sort((a, b) => a - b));
  protected readonly perPage = computed(() => `${this.noun().many.charAt(0).toUpperCase()}${this.noun().many.slice(1)} per page`);

  /** The page asked for, and the button that asked, until that page is shown. */
  private asked: { readonly page: number; readonly pressed?: 'Previous page' | 'Next page' } | null = null;

  constructor() {
    effect(() => {
      const page = this.page();
      const asked = this.asked;
      if (asked?.page !== page) {
        return;
      }

      this.asked = null;
      afterNextRender(
        () => {
          const host = this.host.nativeElement;
          const button = asked.pressed ? host.querySelector<HTMLButtonElement>(`[aria-label="${asked.pressed}"]`) : null;
          (button && !button.disabled ? button : host.querySelector<HTMLElement>('[aria-current="page"]'))?.focus();
        },
        { injector: this.injector },
      );
    });
  }

  protected go(page: number, pressed?: 'Previous page' | 'Next page'): void {
    this.asked = { page, pressed };
    this.pageChange.emit(page);
  }

  protected changeSize(event: Event): void {
    this.pageSizeChange.emit(Number((event.target as HTMLSelectElement).value));
  }
}
