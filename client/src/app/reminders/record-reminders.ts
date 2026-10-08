import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { RecordReminders, Reminder } from '../api/types';
import { Icon } from '../shared/icon';
import { sentenceList } from './reminder-view';
import { ReminderThread } from './reminder-thread';

/**
 * A record's Reminders section (sub-project 5 spec 3 "5b"; the approved sample acknowledge.html): who the emails go to
 * (and the external contacts who never get them), each reminder with its ladder and history, those still coming first,
 * and for a system, its components' open reminders (components keep their own). Editors acknowledge from here.
 */
@Component({
  selector: 'app-record-reminders',
  imports: [Icon, ReminderThread, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="rsec" id="sec-panel-reminders" aria-labelledby="h-panel-reminders">
      <div class="rsec__head">
        <span class="rsec__no">{{ number() }}</span>
        <h2 class="rsec__title" id="h-panel-reminders" tabindex="-1">Reminders</h2>
        <span class="rsec__end">
          @if (counts().open > 0) {
            <span class="stag stag--warn"><span>{{ counts().open }} open</span></span>
          }
          @if (counts().acknowledged > 0) {
            <span class="stag stag--ack"><span>{{ counts().acknowledged }} acknowledged</span></span>
          }
          @if (counts().closed > 0) {
            <span>{{ counts().closed }} closed</span>
          }
        </span>
      </div>
      <div class="rsec__body rsec__body--flush">
        <p class="rsec__intro"><app-icon name="mail" size="xs" /><span>{{ intro() }}</span></p>
        @for (item of reminders().items; track item.id ?? item.subject + item.fieldKey + item.itemId + item.dueOn) {
          <app-reminder-thread
            [reminder]="item"
            [windows]="reminders().windows"
            [today]="reminders().today"
            [recipients]="reminders().recipients"
            [runAt]="reminders().runAt"
            [enabled]="reminders().enabled"
            [canAcknowledge]="canEdit() && item.state === 'open'"
            (acknowledge)="acknowledge.emit($event)"
          />
        } @empty {
          <p class="rsec__group muted">Nothing to remind anyone about: no certificate, secret or watched date of {{ name() }} is within its reminder windows, and its review isn’t overdue.</p>
        }
        @if (reminders().components.length > 0) {
          <p class="rsec__intro rsec__intro--foot">
            <app-icon name="layers" size="xs" />
            <span>
              Components keep their own reminders.
              @for (c of reminders().components; track c.id; let last = $last) {
                <a [routerLink]="['/components', c.id]" fragment="sec-panel-reminders">{{ c.name }}</a> has {{ c.open === 0 ? 'none open' : c.open + ' open' }}{{ last ? '.' : ';' }}
              }
            </span>
          </p>
        }
      </div>
    </section>
  `,
  styles: `
    .rsec__intro { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-3) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel); }
    .rsec__intro--foot { border-top: var(--line) solid var(--c-hairline); border-bottom: 0; }
    .rsec__intro app-icon { display: contents; }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    @media (max-width: 700px) { .rsec__intro { padding: var(--s-3) var(--s-4); } }
  `,
})
export class RecordRemindersSection {
  readonly reminders = input.required<RecordReminders>();
  readonly number = input.required<string>();
  readonly name = input.required<string>();
  readonly canEdit = input(false);

  readonly acknowledge = output<Reminder>();

  protected readonly counts = computed(() => {
    const items = this.reminders().items;
    return {
      open: items.filter((i) => i.state === 'open').length,
      acknowledged: items.filter((i) => i.state === 'acknowledged').length,
      closed: items.filter((i) => i.state === 'closed').length,
    };
  });

  /** Who the emails go to, and who never gets them. */
  protected readonly intro = computed(() => {
    const r = this.reminders();
    const people = sentenceList(r.recipients.map((p) => p.name ?? p.email ?? ''));
    const never = r.neverEmailed.map((p) => p.name ?? p.email ?? '');
    const external = never.length === 0 ? '' : ` ${sentenceList(never)} ${never.length === 1 ? 'is an external contact and never gets' : 'are external contacts and never get'} them.`;
    if (r.recipients.length === 0) {
      return `Nobody gets these reminders: ${this.name()} has no owner email and no internal support contact with an email.${external}`;
    }

    const who = `the owner and the internal support contacts with an email: ${people}.`;
    return r.enabled
      ? `Emailed each morning at ${r.runAt} to ${who}${external}`
      : `Reminders are off, so nothing is emailed. Once an Administrator turns them on, they go each morning at ${r.runAt} to ${who}${external}`;
  });
}
