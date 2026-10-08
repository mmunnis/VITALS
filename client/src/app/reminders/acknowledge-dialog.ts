import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { RecordReminders, Reminder } from '../api/types';
import { formatDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { acknowledgeWords, kindIcon, kindLabel, ladderOf, quietUntil } from './reminder-view';
import { ReminderLadder } from './reminder-ladder';
import { MAX_ACK_NOTE, RemindersService } from './reminders.service';

/**
 * What to acknowledge: the record (and its system's name, for the item's "where"), and the reminder's subject as the
 * dashboard or the record page has it; with its id when it has one (an email's link names it).
 */
export interface AcknowledgeTarget {
  readonly recordId: string;
  readonly recordName: string;
  readonly systemName: string;
  readonly component: boolean;
  readonly subject: 'expiry' | 'review';
  readonly fieldKey: string | null;
  readonly itemId: string | null;
  readonly dueOn: string;
  readonly reminderId?: string | null;
}

/** The reminder a target means, among a record's: by its id when it has one, else by its subject. */
export function findReminder(reminders: RecordReminders, target: AcknowledgeTarget): Reminder | undefined {
  return (
    (target.reminderId ? reminders.items.find((i) => i.id === target.reminderId && i.state !== 'closed') : undefined) ??
    reminders.items.find(
      (i) => i.state !== 'closed' && i.subject === target.subject && i.dueOn === target.dueOn && (target.subject === 'review' || (i.fieldKey === target.fieldKey && i.itemId === target.itemId)),
    )
  );
}

/**
 * Acknowledge (the approved sample acknowledge.html's dialog), for Editors: the item with its days tag, its ladder, what
 * acknowledging does (quiet until the next window, or for the overdue repeat; renewing or reviewing closes it; who its
 * reminders go to), and a required note saying what was done. It reads the record's reminders when it opens, so the
 * ladder shows what went. Escape, Close and Cancel close it without acknowledging.
 */
@Component({
  selector: 'app-acknowledge-dialog',
  imports: [Icon, ReminderLadder],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="ack-title" [attr.aria-describedby]="reminder() ? 'ack-lead' : null" (close)="closed()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="ack-title">Acknowledge reminder</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (reminder(); as r) {
            <div class="ackitem">
              <span class="ackitem__icon" aria-hidden="true"><app-icon [name]="icon()" size="md" /></span>
              <div>
                <span class="kind">{{ kind() }}</span>
                <p [class.ackitem__name]="mono()"><strong>{{ title() }}</strong></p>
                <p class="ackitem__where">{{ where() }}</p>
              </div>
              <span class="dtag" [class.dtag--crit]="tag().tone === 'crit'" [class.dtag--warn]="tag().tone === 'warn'">
                <span class="dtag__k">{{ tag().key }}</span><span class="dtag__v">{{ tag().days }}<small>d</small></span>
              </span>
            </div>
            <div class="field">
              <p class="flabel">{{ r.subject === 'review' ? 'Reminders so far' : 'Its reminders' }}</p>
              <app-reminder-ladder [ladder]="ladder()!" />
            </div>
            <div class="ackwhat">
              <span class="lampbox" aria-hidden="true"></span>
              <div>
                <p><strong id="ack-lead">{{ words()!.lead }}</strong></p>
                <p>{{ words()!.more }}</p>
              </div>
            </div>
            @if (problem(); as problem) {
              <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
            }
            <div class="field">
              <label class="flabel" for="ack-note">What was done <span class="req" aria-hidden="true">*</span><span class="counter" aria-hidden="true">{{ length() }} / {{ max }}</span></label>
              <textarea
                class="textarea"
                id="ack-note"
                #note
                [maxLength]="max"
                required
                aria-required="true"
                aria-describedby="ack-help ack-err"
                [attr.aria-invalid]="noteError() ? 'true' : null"
                [placeholder]="placeholder()"
                (input)="typed()"
              ></textarea>
              <p class="help" id="ack-help">Required. Saved in the record’s reminders with your name and the time, for everyone who can read the record.</p>
              @if (noteError(); as error) {
                <p class="ferror" id="ack-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
              }
            </div>
          } @else if (loadError(); as error) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ error }}</span></p>
          } @else {
            <p class="muted" role="status">Loading its reminders…</p>
          }
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          @if (reminder()) {
            <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null">
              @if (saving()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Acknowledging…
              } @else {
                <app-icon name="ack" />Acknowledge
              }
            </button>
          }
        </div>
      </form>
    </dialog>
  `,
  styles: `
    .ackitem {
      display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center;
      padding: var(--s-3) var(--s-4); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-panel);
    }
    .ackitem__icon {
      display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md);
      border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised);
    }
    .ackitem__name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
    .ackitem__where { font-size: var(--fs-sm); color: var(--c-steel); }
    .ackwhat {
      display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2) var(--s-3); align-items: start;
      padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left: var(--line-3) solid var(--c-amber);
      border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-md);
    }
    .lampbox { margin-top: var(--s-1); width: var(--s-3); height: var(--s-3); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .ackwhat p + p { margin-top: var(--s-1); color: var(--c-steel); font-size: var(--fs-sm); }
    @media (max-width: 700px) {
      .ackitem { grid-template-columns: auto minmax(0, 1fr); }
      .ackitem > :last-child { grid-column: 1 / -1; justify-self: start; }
    }
    @media (forced-colors: active) { .lampbox { forced-color-adjust: none; } }
  `,
})
export class AcknowledgeDialog {
  private readonly reminders = inject(RemindersService);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly note = viewChild<ElementRef<HTMLTextAreaElement>>('note');

  /** The signed-in person's address, so the dialog can say "and you" among who gets the reminders. */
  readonly you = input<string | null>(null);

  /** The reminder was acknowledged: as it stands now. */
  readonly acknowledged = output<Reminder>();

  protected readonly max = MAX_ACK_NOTE;
  private readonly target = signal<AcknowledgeTarget | null>(null);
  private readonly record = signal<RecordReminders | null>(null);
  protected readonly reminder = computed(() => {
    const record = this.record();
    const target = this.target();
    return record && target ? (findReminder(record, target) ?? null) : null;
  });

  protected readonly loadError = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly noteError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly length = signal(0);

  protected readonly icon = computed(() => kindIcon(this.reminder()!));
  protected readonly kind = computed(() => kindLabel(this.reminder()!));
  protected readonly mono = computed(() => this.reminder()?.kind === 'certificate' || this.reminder()?.kind === 'secret');
  protected readonly title = computed(() => (this.reminder()!.subject === 'review' ? `${this.reminder()!.name} needs its review` : this.reminder()!.name));
  protected readonly where = computed(() => {
    const r = this.reminder()!;
    const t = this.target()!;
    const place = t.component ? `${t.systemName} › ${t.recordName}` : t.systemName;
    return r.subject === 'review' ? `${place} · Due ${formatDay(r.dueOn)}` : `${place} · ${r.days < 0 ? 'Expired' : 'Expires'} ${formatDay(r.dueOn)}`;
  });

  protected readonly tag = computed(() => {
    const r = this.reminder()!;
    if (r.subject === 'review') {
      return { key: 'Overdue', days: r.days, tone: 'crit' };
    }

    if (r.days < 0) {
      return { key: 'Expired', days: -r.days, tone: 'crit' };
    }

    return { key: r.days <= 7 ? 'Critical' : r.days <= 30 ? 'Warning' : 'Upcoming', days: r.days, tone: r.days <= 7 ? 'crit' : r.days <= 30 ? 'warn' : '' };
  });

  protected readonly ladder = computed(() => {
    const record = this.record();
    return record && this.reminder() ? ladderOf(this.reminder()!, record.windows, record.today) : null;
  });

  protected readonly words = computed(() => {
    const record = this.record();
    return record && this.reminder() ? acknowledgeWords(this.reminder()!, record.windows, record.overdueRepeatDays, record.today, record.recipients, this.you()) : null;
  });

  protected readonly placeholder = computed(() => {
    const r = this.reminder();
    return r?.subject === 'review'
      ? 'For example: Jordan reviews it with the Applications Team on Monday.'
      : r?.kind === 'secret'
        ? 'For example: New secret requested from the vendor, ticket NW-58812. The vault and the job get it Oct 20.'
        : r?.kind === 'date'
          ? 'For example: Renewal quote received; purchasing has the order.'
          : 'For example: Renewal requested through the PKI form, RITM0041877. The F5 team installs it Oct 9.';
  });

  /** Opens the dialog for a reminder, reading the record's reminders first. */
  async open(target: AcknowledgeTarget): Promise<void> {
    this.target.set(target);
    this.record.set(null);
    this.loadError.set(null);
    this.problem.set(null);
    this.noteError.set(null);
    this.length.set(0);
    this.dialog().nativeElement.showModal();
    try {
      const record = await this.reminders.forRecord(target.recordId);
      this.record.set(record);
      if (!findReminder(record, target)) {
        this.loadError.set('There is nothing to acknowledge for this any more: its date changed, or the record was reviewed.');
        return;
      }

      // The note box exists once the reminder is shown.
      queueMicrotask(() => this.note()?.nativeElement.focus());
    } catch (error) {
      this.loadError.set(loadFailure(error));
    }
  }

  protected typed(): void {
    this.length.set(this.note()?.nativeElement.value.length ?? 0);
    if (this.note()?.nativeElement.value.trim()) {
      this.noteError.set(null);
    }
  }

  protected close(): void {
    if (!this.saving()) {
      this.dialog().nativeElement.close();
    }
  }

  protected closed(): void {
    this.target.set(null);
    this.record.set(null);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    const target = this.target();
    const reminder = this.reminder();
    const note = this.note()?.nativeElement;
    if (this.saving() || !target || !reminder || !note) {
      return;
    }

    if (!note.value.trim()) {
      this.noteError.set('Say what was done, or what happens next.');
      note.focus();
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      const done = await this.reminders.acknowledge({
        recordId: target.recordId,
        subject: reminder.subject,
        fieldKey: reminder.fieldKey,
        itemId: reminder.itemId,
        dueOn: reminder.dueOn,
        note: note.value,
      });
      this.saving.set(false);
      this.dialog().nativeElement.close();
      const last = done.events.filter((e) => e.kind === 'acknowledged').at(-1);
      this.toasts.show(`Acknowledged. ${last ? quietUntil(last, done) : 'Quiet until its next reminder'}.`);
      this.acknowledged.emit(done);
    } catch (error) {
      const errors = validationErrors(error);
      if (errors?.['note']) {
        this.noteError.set(errors['note'][0]);
        note.focus();
      } else {
        this.problem.set(error instanceof HttpErrorResponse && error.status === 409 ? (error.error?.title ?? actionFailure(error, 'acknowledge reminders')) : actionFailure(error, 'acknowledge reminders'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
