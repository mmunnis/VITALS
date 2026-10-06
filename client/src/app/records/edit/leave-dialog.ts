import { ChangeDetectionStrategy, Component, ElementRef, computed, input, signal, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { Change } from './edit-model';

/** What the dialog asks: leaving the page, or discarding the changes and staying. */
export type LeaveQuestion = 'leave' | 'discard';

/**
 * "Leave without saving?" (the sample's leave prompt), and the same question for "Discard changes". It lists the
 * unsaved changes and says that VITALS keeps no drafts. "Stay" (or "Keep editing") has focus, and Escape and the close
 * button mean the same.
 */
@Component({
  selector: 'app-leave-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="leave-title" aria-describedby="leave-text" (close)="closed()">
      <div class="modal__head">
        <h2 id="leave-title">{{ question() === 'leave' ? 'Leave without saving?' : 'Discard your changes?' }}</h2>
        <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="answer(false)"><app-icon name="x" /></button>
      </div>
      <div class="modal__body">
        <p id="leave-text">
          You have {{ count() }} to {{ name() }}.
          {{ question() === 'leave' ? 'VITALS doesn’t keep drafts, so leaving throws them away.' : 'Discarding puts back what is saved.' }}
        </p>
        <ul class="changes" aria-label="Unsaved changes">
          @for (change of changes(); track change.key) {
            <li><span><span class="chgpath">{{ change.section }}</span>{{ ' ' }}{{ change.label }}</span></li>
          }
        </ul>
      </div>
      <div class="modal__foot">
        <button class="btn btn--danger" type="button" (click)="answer(true)">{{ question() === 'leave' ? 'Leave and discard' : 'Discard changes' }}</button>
        <button class="btn btn--primary" type="button" #stay (click)="answer(false)">{{ question() === 'leave' ? 'Stay' : 'Keep editing' }}</button>
      </div>
    </dialog>
  `,
})
export class LeaveDialog {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly stay = viewChild.required<ElementRef<HTMLButtonElement>>('stay');

  /** The record's name. */
  readonly name = input.required<string>();
  readonly changes = input.required<readonly Change[]>();

  protected readonly question = signal<LeaveQuestion>('leave');
  protected readonly count = computed(() => (this.changes().length === 1 ? '1 unsaved change' : `${this.changes().length} unsaved changes`));

  private resolve: ((leave: boolean) => void) | null = null;

  /** Opens the dialog; true when the person chose to leave (or discard). */
  ask(question: LeaveQuestion): Promise<boolean> {
    this.resolve?.(false);
    this.question.set(question);
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }

    this.stay().nativeElement.focus();
    return new Promise((resolve) => (this.resolve = resolve));
  }

  protected answer(leave: boolean): void {
    const resolve = this.resolve;
    this.resolve = null;
    this.dialog().nativeElement.close();
    resolve?.(leave);
  }

  /** Escape closes the dialog: that is "Stay". */
  protected closed(): void {
    this.resolve?.(false);
    this.resolve = null;
  }
}
