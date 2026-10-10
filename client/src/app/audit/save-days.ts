import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { CLOCK } from '../shared/dates';
import { SaveEntry } from './save-entry';
import { type SaveContext, type SaveView, localDay } from './save-view';

/** One day of saves: its heading, and its saves on the spine. */
interface Day {
  readonly day: string;
  readonly label: string;
  readonly sub: string;
  readonly saves: readonly SaveView[];
}

const weekday = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric' });

/**
 * Saves by day, newest first (the audit history spec, 3.1): a heading for each local day ("Today", "Yesterday", then
 * "Thursday, October 8"), with how many saves it has, then its saves on the spine.
 */
@Component({
  selector: 'app-save-days',
  imports: [SaveEntry],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (day of days(); track day.day) {
      <h3 class="tday">{{ day.label }}<span>{{ day.sub }}</span></h3>
      <div class="tl" role="list">
        @for (view of day.saves; track view.key) {
          <app-save-entry [view]="view" [ctx]="ctx()" [open]="open().has(view.key)" [id]="prefix() + '-' + idOf(view.key)" (toggled)="toggled.emit(view.key)" />
        }
      </div>
    }
  `,
  styles: `
    :host { display: block; }
    .tday { display: flex; align-items: baseline; gap: var(--s-1) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .tday span { font: 400 var(--fs-xs)/1.2 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); }
    .tl + .tday { border-top: var(--line) solid var(--c-hairline); }
    @media (max-width: 760px) { .tday { padding: var(--s-2) var(--s-3); } }
  `,
})
export class SaveDays {
  private readonly now = inject(CLOCK);

  readonly views = input.required<readonly SaveView[]>();
  readonly ctx = input.required<SaveContext>();
  readonly open = input<ReadonlySet<string>>(new Set());

  /** Starts each entry's id ("h" in a history, "a" in the Audit log). */
  readonly prefix = input('h');

  readonly toggled = output<string>();

  protected readonly days = computed<Day[]>(() => {
    const now = this.now();
    const today = localDay(now);
    const yesterday = localDay(new Date(now.getFullYear(), now.getMonth(), now.getDate() - 1));
    const days: Day[] = [];
    for (const view of this.views()) {
      const last = days.at(-1);
      if (last?.day === view.day) {
        (last.saves as SaveView[]).push(view);
      } else {
        days.push({ day: view.day, label: '', sub: '', saves: [view] });
      }
    }

    return days.map((d) => {
      const [y, m, dd] = d.day.split('-').map(Number);
      const date = new Date(y!, m! - 1, dd!);
      const name = `${weekday.format(date)}${y !== now.getFullYear() ? `, ${y}` : ''}`;
      const count = `${d.saves.length} ${d.saves.length === 1 ? 'save' : 'saves'}`;
      const near = d.day === today ? 'Today' : d.day === yesterday ? 'Yesterday' : null;
      return { ...d, label: near ?? name, sub: near ? `${name} · ${count}` : count };
    });
  });

  /** A save's key as an element id: letters, digits and dashes. */
  protected idOf(key: string): string {
    return key.replace(/[^A-Za-z0-9]+/g, '-');
  }
}
