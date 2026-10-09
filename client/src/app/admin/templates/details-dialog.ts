import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, inject, input, output, signal, viewChild } from '@angular/core';
import type { TemplateRegisterItem, TemplateSummary } from '../../api/types';
import { Icon } from '../../shared/icon';
import { actionFailure, validationErrors } from '../../shared/problems';
import { TemplatesApi } from './templates-api';

/**
 * Name and description (the admin screens spec 4.6, choice 6): they save at once and aren't versioned, so records show
 * the new name straight away. The name stays unique among active templates.
 */
@Component({
  selector: 'app-details-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="td-title" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="save($event)">
        <div class="modal__head">
          <h2 id="td-title">Name and description</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede">They save at once and aren’t versioned: records show the new name straight away.</p>
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          <div class="field">
            <label class="flabel" for="td-name">Name <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="td-name" autocomplete="off" maxlength="200" [value]="name()" (input)="name.set($any($event.target).value); errors.set({})" [attr.aria-invalid]="errors()['name'] ? 'true' : null" [attr.aria-describedby]="errors()['name'] ? 'td-name-err' : null" />
            @if (errors()['name']; as error) {
              <p class="ferror" id="td-name-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
          <div class="field">
            <label class="flabel" for="td-desc">Description <small>Optional</small></label>
            <textarea class="textarea" id="td-desc" rows="3" maxlength="2000" [value]="description()" (input)="description.set($any($event.target).value)" aria-describedby="td-desc-h" [attr.aria-invalid]="errors()['description'] ? 'true' : null"></textarea>
            <p class="help" id="td-desc-h">What people read when they choose a template for a new record.</p>
            @if (errors()['description']; as error) {
              <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() ? 'true' : null"><app-icon name="check" />{{ busy() ? 'Saving…' : 'Save' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class DetailsDialog {
  private readonly api = inject(TemplatesApi);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly template = input.required<TemplateRegisterItem>();
  readonly saved = output<TemplateSummary>();
  readonly closed = output();

  protected readonly name = signal('');
  protected readonly description = signal('');
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);

  constructor() {
    afterNextRender(() => {
      this.name.set(this.template().name);
      this.description.set(this.template().description ?? '');
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLInputElement>('#td-name')?.focus();
    });
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    if (!this.name().trim()) {
      this.errors.set({ name: 'Enter a name.' });
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      const summary = await this.api.details(this.template().id, this.name().trim(), this.description().trim() || null);
      this.busy.set(false);
      this.saved.emit(summary);
      this.dialog().nativeElement.close();
    } catch (error) {
      this.busy.set(false);
      const errors = validationErrors(error);
      if (errors) {
        this.errors.set(Object.fromEntries(Object.entries(errors).map(([k, v]) => [k, v[0] ?? ''])));
      } else {
        this.problem.set(actionFailure(error, 'change templates'));
      }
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
