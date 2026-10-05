import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A screen that is not built yet (the record editor and viewer, search and the dashboard come later). */
@Component({
  selector: 'app-placeholder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-head">
      <p class="eyebrow">VITALS</p>
      <h1 class="page-title" tabindex="-1" data-focus>{{ heading() }}</h1>
      <p class="page-sub">This screen is not built yet.</p>
    </section>
  `,
  styles: `
    .page-head { padding-bottom: var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .eyebrow { font: 600 var(--fs-xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .page-title { margin-top: var(--s-1); font: 700 var(--fs-2xl)/1.05 var(--f-label); letter-spacing: 0.005em; }
    .page-sub { margin-top: var(--s-1); color: var(--c-steel); font-size: var(--fs-md); }
  `,
})
export class Placeholder {
  /** From the route's data. */
  readonly heading = input.required<string>();
}
