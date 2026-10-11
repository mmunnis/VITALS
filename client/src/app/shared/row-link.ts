import { Directive, ElementRef, inject } from '@angular/core';

/** What a click in the row is left to: the controls in it, and their labels. */
const OWN_CLICKS = 'a, button, input, select, textarea, label, summary, [role="button"], [contenteditable="true"]';

/**
 * Makes a whole table row open its record: a click anywhere in the row that isn't on a control follows the row's
 * link (`a[data-row-link]`), which stays the one keyboard and screen reader way in. Command-, Control- and
 * Shift-click open it in a new tab, other buttons and a click that ends a text selection do nothing.
 *
 * Done in script because a link's `::after` stretched over the row can't be kept to it: Safari (26.6) doesn't position
 * table rows (`position: relative` on a `<tr>` computes to static), so every row's layer covered the whole page and
 * every click opened the last row's record.
 */
@Directive({
  selector: '[appRowLink]',
  host: { '(click)': 'open($event)' },
})
export class RowLink {
  private readonly row = inject<ElementRef<HTMLElement>>(ElementRef);

  open(event: MouseEvent): void {
    const target = event.target as Element | null;
    if (event.defaultPrevented || event.button !== 0 || !target || target.closest(OWN_CLICKS)) {
      return;
    }

    if ((window.getSelection()?.toString() ?? '') !== '') {
      return;
    }

    const link = this.row.nativeElement.querySelector<HTMLAnchorElement>('a[data-row-link]');
    if (!link) {
      return;
    }

    if (event.metaKey || event.ctrlKey || event.shiftKey) {
      window.open(link.href, '_blank', 'noopener');
      return;
    }

    link.click();
  }
}
