import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output } from '@angular/core';
import { Icon } from './icon';

/** Rows-per-page choices; a remembered size that isn't one of them is offered too. */
export const PAGE_SIZES: readonly number[] = [10, 25, 50, 100];

/**
 * A register's foot: rows per page on the left, the position and the page buttons on the right (the 2a samples'
 * pager). Long runs of pages are shortened to the first, the last and the ones around the current page. A screen that
 * offers rows per page elsewhere (the Search page) shows the position and buttons alone, and may take the focus itself.
 */
@Component({
  selector: 'app-pager',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (sizeChoice()) {
      <div class="reg__foot">
        <label class="rpp">Rows per page
          <span class="select select--sm">
            <select [value]="pageSize()" (change)="changeSize($event)">
              @for (size of sizes(); track size) {
                <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
        </label>
        <ng-container *ngTemplateOutlet="nav" />
      </div>
    } @else {
      <ng-container *ngTemplateOutlet="nav" />
    }
    <ng-template #nav>
      <nav class="pager" [attr.aria-label]="label()">
        <span class="pager__pos">{{ position() }}</span>
        @if (pages() > 1) {
          <button class="btn btn--sm btn--icon" type="button" aria-label="Previous page" [disabled]="page() === 1" (click)="go(page() - 1, 'Previous page')">
            <app-icon name="chevl" size="xs" />
          </button>
          @for (item of items(); track $index) {
            @if (item === null) {
              <span class="pager__gap" aria-hidden="true">…</span>
            } @else {
              <button class="btn btn--sm" type="button" [attr.aria-label]="'Page ' + item" [attr.aria-current]="item === page() ? 'page' : null" (click)="go(item)">{{ item }}</button>
            }
          }
          <button class="btn btn--sm btn--icon" type="button" aria-label="Next page" [disabled]="page() === pages()" (click)="go(page() + 1, 'Next page')">
            <app-icon name="chev" size="xs" />
          </button>
        }
      </nav>
    </ng-template>
  `,
  styles: `:host { display: block; } .pager__gap { padding: 0 var(--s-1); }`,
})
export class Pager {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly total = input.required<number>();

  /** The name of the page buttons' landmark. */
  readonly label = input('Pages');

  /** Rows per page, beside the pages (the lists), or not (the Search page has its own). */
  readonly sizeChoice = input(true);

  /** The pager keeps the focus after a page change; or the screen moves it (the Search page, to its results). */
  readonly keepFocus = input(true);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));

  protected readonly sizes = computed(() => [...new Set([...PAGE_SIZES, this.pageSize()])].sort((a, b) => a - b));

  protected readonly position = computed(() => {
    const from = (this.page() - 1) * this.pageSize() + 1;
    const to = Math.min(this.total(), this.page() * this.pageSize());
    return this.total() === 0 ? '0 of 0' : `${from}–${to} of ${this.total()}`;
  });

  /** Page numbers to show, with null where a run is left out. */
  protected readonly items = computed<(number | null)[]>(() => {
    const pages = this.pages();
    const page = this.page();
    if (pages <= 7) {
      return Array.from({ length: pages }, (_, i) => i + 1);
    }

    const shown = [...new Set([1, pages, page - 1, page, page + 1])].filter((n) => n >= 1 && n <= pages).sort((a, b) => a - b);
    return shown.flatMap((n, i) => (i > 0 && n - shown[i - 1]! > 1 ? [null, n] : [n]));
  });

  /**
   * Moves to a page and keeps focus in the pager. Focus stays on Previous or Next while that button can still be used
   * (so holding Enter pages on); when it becomes disabled, or a page number was pressed, it goes to the page now shown.
   */
  protected go(page: number, pressed?: 'Previous page' | 'Next page'): void {
    this.pageChange.emit(page);
    if (!this.keepFocus()) {
      return;
    }

    afterNextRender(
      () => {
        const host = this.host.nativeElement;
        const button = pressed ? host.querySelector<HTMLButtonElement>(`[aria-label="${pressed}"]`) : null;
        (button && !button.disabled ? button : host.querySelector<HTMLElement>('[aria-current="page"]'))?.focus();
      },
      { injector: this.injector },
    );
  }

  protected changeSize(event: Event): void {
    this.pageSizeChange.emit(Number((event.target as HTMLSelectElement).value));
  }
}
