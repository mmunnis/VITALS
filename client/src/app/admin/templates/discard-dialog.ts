import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, computed, inject, output, signal, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { changesSince } from './draft-model';
import { DraftStore } from './draft-store';
import { TemplatesApi } from './templates-api';

/**
 * Discard the draft? (the editor sample's): what it throws away, change by change, that the published version stays as
 * it is and no record is affected, and that discarding goes in the audit log. A template never published goes with
 * its draft. Keep the draft is the default.
 */
@Component({
  selector: 'app-discard-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = store.editor()!;
    <dialog class="modal modal--sm" #dialog aria-labelledby="dd-title" aria-describedby="dd-lede" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="go($event)">
        <div class="modal__head">
          <h2 id="dd-title">Discard the draft?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          @if (e.template.currentVersion === 0) {
            <p class="modal__lede" id="dd-lede">{{ e.template.name }} has never been published, so discarding its draft removes the template.</p>
          } @else {
            <p class="modal__lede" id="dd-lede">
              This throws away its {{ changes().length }} {{ changes().length === 1 ? 'change' : 'changes' }}. Version {{ e.template.currentVersion }} stays as it is, and no record is affected.
            </p>
            @if (changes().length > 0) {
              <ul class="changes">
                @for (change of changes(); track $index) {
                  <li><span><span class="chgpath">{{ change.where }}</span> {{ change.what }}</span></li>
                }
              </ul>
            }
          }
          <p class="help">Discarding is recorded in the audit log.</p>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" data-keep (click)="close()">Keep the draft</button>
          <button class="btn btn--danger" type="submit" [attr.aria-disabled]="busy() ? 'true' : null"><app-icon name="trash" />{{ busy() ? 'Discarding…' : 'Discard draft' }}</button>
        </div>
      </form>
    </dialog>
  `,
  styles: `.changes { border-top: 0; padding-top: 0; }`,
})
export class DiscardDialog {
  protected readonly store = inject(DraftStore);
  private readonly api = inject(TemplatesApi);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The draft went: the editor goes to the Templates page. */
  readonly discarded = output();
  readonly closed = output();

  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly changes = computed(() => changesSince(this.store.model(), this.store.editor()?.base ?? null));

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLElement>('[data-keep]')?.focus();
    });
  }

  protected async go(event: Event): Promise<void> {
    event.preventDefault();
    const editor = this.store.editor();
    if (this.busy() || !editor?.draft) {
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.store.flush();
      const stamp = this.store.editor()?.draft?.concurrencyStamp ?? editor.draft.concurrencyStamp;
      await this.api.discard(editor.template.id, stamp);
      this.toasts.show(
        editor.template.currentVersion === 0
          ? `Draft discarded. ${editor.template.name} is gone.`
          : `Draft discarded. ${editor.template.name} is at version ${editor.template.currentVersion}, with no draft.`,
      );
      this.busy.set(false);
      this.discarded.emit();
      this.dialog().nativeElement.close();
    } catch (error) {
      this.busy.set(false);
      this.problem.set(conflictOf(error)?.title ?? actionFailure(error, 'discard drafts'));
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }
}
