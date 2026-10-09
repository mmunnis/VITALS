import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, inject, output, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type ChangePasswordRequest } from '../api/types';
import { Icon } from '../shared/icon';
import { actionFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';

type Field = 'currentPassword' | 'newPassword' | 'repeat';

/**
 * "Change your password" (the account menu, the admin screens spec 3.7): the current password, then the new one twice
 * (`POST me/password`). The API checks the current one (a wrong one counts towards the lockout) and the rules; this
 * session stays signed in and every other one ends. The passwords are read from the inputs when sent and cleared when
 * the dialog closes: nothing keeps them.
 */
@Component({
  selector: 'app-change-password-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="cp-title" (close)="closed.emit()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="cp-title">Change your password</h2>
          <button class="btn btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede">Your other sessions end when it changes. You stay signed in here.</p>
          @if (problem(); as problem) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <div class="fld">
            <label class="flabel" for="cp-current">Current password</label>
            <input #current class="input" id="cp-current" type="password" autocomplete="current-password" spellcheck="false" [attr.aria-invalid]="errors()['currentPassword'] ? 'true' : null" aria-describedby="cp-current-err" (input)="clear('currentPassword')" />
            @if (errors()['currentPassword']; as message) {
              <p class="ferror" id="cp-current-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
          </div>
          <div class="fld">
            <label class="flabel" for="cp-new">New password</label>
            <input #next class="input" id="cp-new" type="password" autocomplete="new-password" spellcheck="false" [attr.aria-invalid]="errors()['newPassword'] ? 'true' : null" aria-describedby="cp-new-help cp-new-err" (input)="clear('newPassword')" />
            <p class="help" id="cp-new-help">At least 12 characters, with a capital, a small letter, a digit and a symbol.</p>
            @if (errors()['newPassword']; as message) {
              <p class="ferror" id="cp-new-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
          </div>
          <div class="fld">
            <label class="flabel" for="cp-repeat">New password again</label>
            <input #repeat class="input" id="cp-repeat" type="password" autocomplete="new-password" spellcheck="false" [attr.aria-invalid]="errors()['repeat'] ? 'true' : null" aria-describedby="cp-repeat-err" (input)="clear('repeat')" />
            @if (errors()['repeat']; as message) {
              <p class="ferror" id="cp-repeat-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
            }
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null"><app-icon name="key" />{{ saving() ? 'Changing…' : 'Change password' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class ChangePasswordDialog {
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly current = viewChild.required<ElementRef<HTMLInputElement>>('current');
  private readonly next = viewChild.required<ElementRef<HTMLInputElement>>('next');
  private readonly repeat = viewChild.required<ElementRef<HTMLInputElement>>('repeat');

  /** The dialog closed, changed or not. */
  readonly closed = output();

  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Partial<Record<Field, string>>>>({});

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.current().nativeElement.focus();
    });
  }

  protected clear(field: Field): void {
    this.errors.update((errors) => ({ ...errors, [field]: undefined }));
  }

  protected close(): void {
    for (const input of [this.current(), this.next(), this.repeat()]) {
      input.nativeElement.value = '';
    }

    this.dialog().nativeElement.close();
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    const body: ChangePasswordRequest = { currentPassword: this.current().nativeElement.value, newPassword: this.next().nativeElement.value };
    if (body.newPassword !== this.repeat().nativeElement.value) {
      this.errors.set({ repeat: 'The two new passwords differ. Type the new one again.' });
      this.repeat().nativeElement.focus();
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      await firstValueFrom(this.http.post<void>(`${apiBase}/me/password`, body));
      this.toasts.show('Your password is changed. Any other sessions have ended.');
      this.close();
    } catch (error) {
      const errors = validationErrors(error);
      if (errors) {
        this.errors.set({ currentPassword: errors['currentPassword']?.[0], newPassword: errors['newPassword']?.[0] });
        (errors['currentPassword'] ? this.current() : this.next()).nativeElement.focus();
      } else {
        this.problem.set(actionFailure(error, 'change your password'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
