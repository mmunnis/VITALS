import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { Reminder, ReminderAcknowledgement } from '../api/types';
import { quietUntil } from './reminder-view';

const momentFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/**
 * An acknowledged item (the dashboard sample's tag strip under its row): who acknowledged it and when, how long it stays
 * quiet, and their note.
 */
@Component({
  selector: 'app-acknowledged-note',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ack">
      <span class="stag stag--ack"><span>Acknowledged</span></span>
      <span class="ack__who"><b>{{ acknowledgement().by }}</b>, {{ moment() }} · <span class="ack__until">{{ until() }}</span></span>
      <p class="ack__note">{{ acknowledgement().note }}</p>
    </div>
  `,
  styles: `
    .ack {
      display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: start;
      padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-left: var(--line-3) solid var(--c-amber);
      border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm);
    }
    .ack__who b { font-weight: 600; }
    .ack__note { grid-column: 2; color: var(--c-ink); max-width: var(--prose-w); overflow-wrap: anywhere; white-space: pre-line; }
    .ack__note::before { content: '“'; color: var(--c-steel); }
    .ack__note::after { content: '”'; color: var(--c-steel); }
    .ack__until { color: var(--c-steel); }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    @media (max-width: 520px) { .ack { grid-template-columns: minmax(0, 1fr); } .ack__note { grid-column: 1; } }
  `,
})
export class AcknowledgedNote {
  readonly acknowledgement = input.required<ReminderAcknowledgement>();
  readonly reminder = input.required<Pick<Reminder, 'subject' | 'dueOn'>>();

  protected readonly moment = computed(() => {
    const at = new Date(this.acknowledgement().at);
    return `${momentFormat.format(at)} at ${timeFormat.format(at)}`;
  });

  protected readonly until = computed(() => quietUntil(this.acknowledgement(), this.reminder()));
}
