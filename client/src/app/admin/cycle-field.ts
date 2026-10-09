import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { CycleImpact } from './lookups-words';

/**
 * A class's review cycle on the Lookups page (the lookups sample): the days, a gauge of them against a year, and, when
 * they differ from what is saved, what that does to the class's systems' reviews.
 */
@Component({
  selector: 'app-cycle-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="lk-days">
      <span class="affix">
        <label class="sr-only" [for]="id()">Review cycle for class {{ code() }}, in days</label>
        <input class="input input--sm mono" inputmode="numeric" autocomplete="off" maxlength="4" [id]="id()" [value]="days()" [attr.aria-invalid]="error() ? 'true' : null" [attr.aria-describedby]="error() ? id() + '-err' : null" (input)="typed($event)" />
        <span class="affix__end">days</span>
      </span>
      <span class="cyc" [class.is-changed]="changed()" aria-hidden="true"><i [style.width.%]="fill()"></i></span>
    </div>
    @if (impact(); as impact) {
      <div class="lk-impact">{{ impact.moves }}@if (impact.overdue) { <b>{{ impact.overdue }}</b> {{ impact.overdueNames }}}@if (impact.back) { <b>{{ impact.back }}</b> {{ impact.backVerb }}}</div>
    }
  `,
  styles: `
    :host { display: block; --cyc-w: 96px; --lk-days: 132px; }
    .lk-days { display: flex; align-items: center; gap: var(--s-3); }
    .affix { width: var(--lk-days); flex: none; }
    .input { text-align: right; font-variant-numeric: tabular-nums; }
    .cyc { position: relative; width: var(--cyc-w); height: var(--gauge-h); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); overflow: hidden; flex: none; }
    .cyc i { position: absolute; left: 0; top: 0; bottom: 0; background: var(--c-steel); transition: width var(--dur) var(--ease); }
    .cyc.is-changed i { background: var(--c-amber); }
    .lk-impact { margin-top: var(--s-2); padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-amber-line); border-left-width: var(--line-3); border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-xs); line-height: 1.45; color: var(--c-ink); }
    .lk-impact b { font-weight: 600; }
    @media (forced-colors: active) { .cyc i { forced-color-adjust: none; background: CanvasText; } }
    @media (prefers-reduced-motion: reduce) { .cyc i { transition: none; } }
  `,
})
export class CycleField {
  readonly id = input.required<string>();
  readonly code = input.required<string>();
  /** The days as typed. */
  readonly days = input.required<string>();
  readonly impact = input<CycleImpact | null>(null);
  readonly changed = input(false);
  readonly error = input<string | null>(null);

  readonly daysChange = output<string>();

  /** The gauge: the cycle against a year. */
  protected readonly fill = computed(() => Math.min(100, (Number(this.days()) || 0) / 3.65));

  protected typed(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = input.value.replace(/\D/g, '');
    if (digits !== input.value) {
      input.value = digits;
    }

    this.daysChange.emit(digits);
  }
}
