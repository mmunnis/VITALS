import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/** How a link type reads from each end (the lookups sample): "Record A depends on → Record B", and back. */
@Component({
  selector: 'app-link-reads',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="reads" role="group" aria-label="How it reads">
      <span><em>Record A</em><b>{{ (label() || '…').toLowerCase() }}</b><app-icon name="arrow" size="xs" /><em>Record B</em></span>
      <span><em>Record B</em><b>{{ (inverse() || '…').toLowerCase() }}</b><app-icon name="arrow" size="xs" /><em>Record A</em></span>
    </span>
  `,
  styles: `
    .reads { display: flex; flex-direction: column; gap: var(--s-1); margin-top: var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .reads > span { display: flex; align-items: center; gap: var(--s-1); flex-wrap: wrap; }
    b { color: var(--c-ink); font-weight: 600; }
    em { font-style: normal; color: var(--c-ink); padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
  `,
})
export class LinkReads {
  readonly label = input.required<string>();
  readonly inverse = input.required<string>();
}
