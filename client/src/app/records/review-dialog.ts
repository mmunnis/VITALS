import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { AddedReview } from '../api/types';
import { CLOCK, formatDay, isoDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { MAX_NOTE_LENGTH, ReviewsService } from './reviews.service';

/**
 * "Mark reviewed" (the 2a component sample's dialog): the person confirms the record is still accurate, with an
 * optional note. It says when the next review will be due, records the review, and hands the new dates to the page.
 * Escape, Close and Cancel close it without recording anything.
 */
@Component({
  selector: 'app-review-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="rv-title" (close)="closed()">
      <form (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="rv-title">Mark reviewed</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p>You confirm that <strong>{{ name() }}</strong> is still accurate.</p>
          <dl class="rv-facts">
            <div><dt class="label">Reviewed</dt><dd>Today, {{ today() }}</dd></div>
            <div><dt class="label">Next review due</dt><dd>{{ nextDue() }}</dd></div>
          </dl>
          @if (problem(); as problem) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <div class="fld">
            <label class="flabel" for="rv-note">Note<small>Optional</small></label>
            <textarea class="textarea" id="rv-note" #noteInput [maxLength]="maxNote" placeholder="What did you check? For example: confirmed the schedule with Payroll." aria-describedby="rv-help"></textarea>
            <p class="help" id="rv-help">Saved with the review in this record’s history.</p>
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving()"><app-icon name="check" />{{ saving() ? 'Saving…' : 'Mark reviewed' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class ReviewDialog {
  private readonly reviews = inject(ReviewsService);
  private readonly now = inject(CLOCK);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly noteInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('noteInput');

  readonly recordId = input.required<string>();
  readonly name = input.required<string>();

  /** The record's review cycle in days (its class's, or for a component its system's), when known. */
  readonly cycleDays = input<number | null>(null);

  /** The review was recorded: the record's new review dates. */
  readonly reviewed = output<AddedReview>();

  protected readonly maxNote = MAX_NOTE_LENGTH;
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly today = computed(() => formatDay(isoDay(this.now())));

  protected readonly nextDue = computed(() => {
    const days = this.cycleDays();
    if (!days) {
      return 'Set by the record’s review cycle';
    }

    const due = new Date(this.now());
    due.setUTCDate(due.getUTCDate() + days);
    return formatDay(isoDay(due));
  });

  open(): void {
    this.problem.set(null);
    this.noteInput().nativeElement.value = '';
    this.dialog().nativeElement.showModal();
    this.noteInput().nativeElement.focus();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.problem.set(null);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      const added = await this.reviews.markReviewed(this.recordId(), this.noteInput().nativeElement.value);
      this.close();
      this.reviewed.emit(added);
    } catch (error) {
      this.problem.set(actionFailure(error, 'mark records reviewed'));
    } finally {
      this.saving.set(false);
    }
  }
}
