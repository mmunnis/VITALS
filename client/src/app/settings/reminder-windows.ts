import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { ReminderLadder } from '../reminders/reminder-ladder';
import type { Ladder } from '../reminders/reminder-view';
import { Icon } from '../shared/icon';

/** The longest window the API takes, in days. */
export const MAX_WINDOW_DAYS = 365;

/**
 * The reminder windows (the approved sample reminders-admin.html): a chip for each window, longest first, each with ×,
 * the day itself as a fixed chip, and Days + Add; under them the ladder they make. Read-only when the server's
 * configuration sets them. What the page projects (the help, the server's error) goes between the chips and the ladder.
 */
@Component({
  selector: 'app-reminder-windows',
  imports: [Icon, ReminderLadder],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="wchips">
      @for (days of windows(); track days) {
        <span class="wchip">
          <span class="wchip__v">{{ days }}<small>days</small></span>
          @if (!locked()) {
            <button class="wchip__x" type="button" [attr.aria-label]="'Remove the ' + days + '-day window'" (click)="remove(days)"><app-icon name="x" size="xs" /></button>
          }
        </span>
      }
      <span class="wchip wchip--end"><span class="wchip__v">On the day</span></span>
      @if (!locked()) {
        <span class="wadd">
          <input #days class="input input--sm" id="win-add" type="text" inputmode="numeric" placeholder="Days" aria-label="Days before a date" (keydown.enter)="add($event, days)" />
          <button class="btn" type="button" (click)="add($event, days)"><app-icon name="plus" />Add</button>
        </span>
      }
    </div>
    @if (problem(); as problem) {
      <p class="ferror" role="alert"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p>
    }
    <ng-content />
    <div class="win-ladder"><app-reminder-ladder [ladder]="ladder()" /></div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); }
    .wchips { display: flex; flex-wrap: wrap; gap: var(--s-2); align-items: center; }
    .wchip { display: inline-flex; align-items: stretch; height: var(--control-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden; }
    .wchip__v { display: flex; align-items: baseline; gap: var(--s-1); padding: 0 var(--s-3); align-self: center; font: 700 var(--fs-xl)/1 var(--f-label); font-variant-numeric: tabular-nums; }
    .wchip__v small { font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    .wchip__x { display: grid; place-items: center; width: var(--control-h-sm); border: 0; border-left: var(--line) solid var(--c-hairline); background: var(--c-panel); color: var(--c-steel); }
    .wchip__x:hover { color: var(--c-red); background: var(--c-red-soft); }
    .wchip__x:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    .wchip--end { border-style: dashed; color: var(--c-red); }
    .wchip--end .wchip__v { color: var(--c-red); font-size: var(--fs-md); }
    .wadd { display: inline-flex; align-items: center; }
    .wadd .input { width: var(--wadd-w); border-top-right-radius: 0; border-bottom-right-radius: 0; font-variant-numeric: tabular-nums; }
    .wadd .btn { border-top-left-radius: 0; border-bottom-left-radius: 0; border-left: 0; }
    .win-ladder { max-width: var(--ladder-max); margin-top: var(--s-2); }
  `,
})
export class ReminderWindows {
  /** The windows, longest first. */
  readonly windows = input.required<readonly number[]>();

  /** Set by the server's configuration: shown, not changed. */
  readonly locked = input(false);

  readonly windowsChange = output<number[]>();

  protected readonly problem = signal<string | null>(null);

  /** The ladder the windows make: a step for each, then the day itself. */
  protected readonly ladder = computed<Ladder>(() => {
    const stops = [
      ...this.windows().map((days) => ({ label: String(days), days: true, state: '' as const, sub: 'Reminder' })),
      { label: 'Date', days: false, state: 'end' as const, sub: 'On the day' },
    ];
    return { stops, needle: null, spoken: `Reminders at ${this.windows().map((d) => `${d} days`).join(', ')}, and on the day.` };
  });

  protected remove(days: number): void {
    if (this.windows().length === 1) {
      this.problem.set('Keep at least one window.');
      return;
    }

    this.problem.set(null);
    this.windowsChange.emit(this.windows().filter((w) => w !== days));
  }

  protected add(event: Event, input: HTMLInputElement): void {
    event.preventDefault();
    const text = input.value.trim();
    const days = Number(text);
    if (!/^\d+$/.test(text) || days < 1 || days > MAX_WINDOW_DAYS) {
      this.problem.set(`Use a number of days from 1 to ${MAX_WINDOW_DAYS}.`);
      return;
    }

    if (this.windows().includes(days)) {
      this.problem.set(`There is a ${days}-day window already.`);
      return;
    }

    this.problem.set(null);
    input.value = '';
    this.windowsChange.emit([...this.windows(), days].sort((a, b) => b - a));
  }
}
