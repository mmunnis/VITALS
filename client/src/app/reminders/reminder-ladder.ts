import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { Ladder } from './reminder-view';

/**
 * The window ladder (the 5 samples' new shape): a reminder's windows as a stepped scale, 90, 30 and 7 days then the
 * date (or, for an overdue review, its due date, its reminders so far and the next), each with a lamp: solid when that
 * reminder went, amber when someone acknowledged it, dashed when it is still to come. The needle marks today inside its
 * step. Steps are equal, not to scale: what matters is which window an item is in. Screen readers hear it as one line.
 */
@Component({
  selector: 'app-reminder-ladder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ladder" [class.ladder--sm]="small()" [class.ladder--bare]="!ladder().needle" role="img" [attr.aria-label]="ladder().spoken">
      <div class="ladder__track">
        @if (ladder().needle; as needle) {
          <span class="ladder__needle" [class.is-right]="needle.side === 'right'" [class.is-left]="needle.side === 'left'" [style.--pos]="needle.pos" aria-hidden="true">
            <b>{{ needle.key }} <span>{{ needle.value }}</span></b><i></i>
          </span>
        }
        <div class="ladder__rail" aria-hidden="true">
          @if (ladder().needle; as needle) {
            <span class="ladder__past" [style.--at.%]="needle.pos * 100"></span>
          }
        </div>
        <div class="ladder__stops" aria-hidden="true">
          @for (stop of ladder().stops; track $index) {
            <span class="ladder__stop" [class]="stateClasses(stop.state)" [style.--p]="position($index)">
              <span class="ladder__w">{{ stop.label }}@if (stop.days) {<small>d</small>}</span>
              <span class="ladder__s">{{ stop.sub }}</span>
            </span>
          }
        </div>
      </div>
    </div>
  `,
  styles: `
    .ladder { padding: 0 var(--s-3); }
    .ladder__track { position: relative; padding-top: var(--needle-h); }
    .ladder__rail { position: relative; height: var(--ladder-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-panel); }
    .ladder__past {
      position: absolute; left: 0; top: 0; bottom: 0; width: var(--at, 0%); border-right: var(--line) solid var(--c-steel);
      background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), transparent var(--line) var(--hatch));
    }
    .ladder__stops { position: relative; height: var(--ladder-lbl-h); }
    .ladder__stop {
      position: absolute; top: 0; left: calc(var(--p, 0) * 100%); transform: translateX(-50%);
      display: flex; flex-direction: column; align-items: center; gap: var(--s-0); padding-top: var(--s-2); text-align: center; white-space: nowrap;
    }
    .ladder__stop::before {
      content: ''; position: absolute; top: calc(-1 * (var(--ladder-h) + var(--lamp-lg)) / 2 - var(--line)); left: 50%; margin-left: calc(-1 * var(--lamp-lg) / 2);
      width: var(--lamp-lg); height: var(--lamp-lg); box-sizing: border-box; border: var(--line-2) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-raised);
    }
    .ladder__stop:first-child { transform: translateX(calc(-1 * var(--lamp-lg) / 2)); align-items: flex-start; text-align: left; }
    .ladder__stop:first-child::before { left: 0; margin-left: 0; }
    .ladder__stop:last-child { transform: translateX(calc(-100% + var(--lamp-lg) / 2)); align-items: flex-end; text-align: right; }
    .ladder__stop:last-child::before { left: auto; right: 0; margin-left: 0; }
    .ladder__w { font: 700 var(--fs-lg)/1 var(--f-label); font-variant-numeric: tabular-nums; letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .ladder__w small { font-size: var(--fs-xs); margin-left: var(--s-0); text-transform: none; }
    .ladder__s { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.3; }
    .is-sent::before { border-style: solid; border-color: var(--c-ink); background: var(--c-ink); }
    .is-ack::before { border-style: solid; border-color: var(--c-amber-line); background: var(--c-amber); }
    .is-next .ladder__s { color: var(--c-ink); font-weight: 600; }
    .is-end::before { border-style: solid; border-color: var(--c-red); background: var(--c-red-soft); }
    .is-end .ladder__w { color: var(--c-red); }
    .is-end.is-sent::before { background: var(--c-red); }
    .is-skip::before { border-style: solid; border-color: var(--c-hairline-strong); background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), var(--c-raised) var(--line) var(--s-1)); }
    .is-skip .ladder__w { color: var(--c-steel); }
    .ladder__needle { position: absolute; top: 0; left: calc(var(--pos, 0) * 100%); transform: translateX(-50%); display: flex; flex-direction: column; align-items: center; pointer-events: none; z-index: 1; }
    .ladder__needle.is-right { transform: translateX(calc(-100% + var(--line))); align-items: flex-end; }
    .ladder__needle.is-left { transform: translateX(calc(-1 * var(--line))); align-items: flex-start; }
    .ladder__needle b {
      display: inline-flex; gap: var(--s-1); align-items: baseline; white-space: nowrap; padding: var(--s-0) var(--s-2); background: var(--c-block); color: var(--c-on-block);
      border-radius: var(--r-1); font: 700 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    .ladder__needle b span { font: 500 var(--fs-mono-sm)/1.2 var(--f-mono); letter-spacing: 0; text-transform: none; }
    .ladder__needle i { width: var(--line-2); height: calc(var(--ladder-h) + var(--s-3)); background: var(--c-block); }
    .ladder--sm .ladder__w { font-size: var(--fs-md); }
    .ladder--bare .ladder__track { padding-top: var(--s-3); }
    @media (max-width: 520px) { .ladder__s { font-size: var(--fs-2xs); } }
    @media (forced-colors: active) { .ladder__stop::before, .ladder__past, .ladder__needle b, .ladder__needle i { forced-color-adjust: none; } }
  `,
})
export class ReminderLadder {
  readonly ladder = input.required<Ladder>();
  readonly small = input(false);

  private readonly count = computed(() => this.ladder().stops.length);

  protected position(index: number): number {
    return this.count() > 1 ? index / (this.count() - 1) : 0;
  }

  protected stateClasses(state: string): string {
    return ['ladder__stop', ...state.split(' ').filter(Boolean).map((s) => `is-${s}`)].join(' ');
  }
}
