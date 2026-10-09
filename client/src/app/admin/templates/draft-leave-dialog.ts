import { ChangeDetectionStrategy, Component, ElementRef, inject, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import { DraftStore } from './draft-store';

/**
 * Leaving the editor while the draft's latest changes aren't saved (a save failed, or someone else saved the draft
 * first): the draft keeps what it had, and leaving throws the rest away. Stay has the focus.
 */
@Component({
  selector: 'app-draft-leave-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="dl-title" aria-describedby="dl-text" (close)="closed()">
      <div class="modal__head">
        <h2 id="dl-title">Leave without saving?</h2>
        <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="answer(false)"><app-icon name="x" /></button>
      </div>
      <div class="modal__body">
        <p id="dl-text">Your latest changes to the draft weren’t saved{{ store.failure() ? ': ' + store.failure() : '.' }} The draft keeps what it had; leaving throws the rest away.</p>
      </div>
      <div class="modal__foot">
        <button class="btn btn--danger" type="button" (click)="answer(true)">Leave and discard</button>
        <button class="btn btn--primary" type="button" #stay (click)="answer(false)">Stay</button>
      </div>
    </dialog>
  `,
})
export class DraftLeaveDialog {
  protected readonly store = inject(DraftStore);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly stay = viewChild.required<ElementRef<HTMLButtonElement>>('stay');
  private resolve: ((leave: boolean) => void) | null = null;

  /** Opens the dialog; true when the person chose to leave. */
  ask(): Promise<boolean> {
    this.resolve?.(false);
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

  protected closed(): void {
    this.resolve?.(false);
    this.resolve = null;
  }
}
