import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, inject, Injector, output, signal, viewChild } from '@angular/core';
import type { TemplateAppliesTo } from '../../api/types';
import { Icon } from '../../shared/icon';
import { actionFailure, validationErrors } from '../../shared/problems';
import { ToastService } from '../../shared/toast.service';
import { TemplateStarts } from './template-starts';
import { TemplatesApi } from './templates-api';

/**
 * New template (the admin screens spec 4.2 and 4.6, and the templates sample's dialog): its name, unique among active
 * templates, and its kind, which can't change later; and what it starts with, the core fields every record has and a
 * Certificates and secrets section. It opens as a draft: nobody can choose it until version 1 is published.
 */
@Component({
  selector: 'app-new-template-dialog',
  imports: [Icon, TemplateStarts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="nt-title" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="create($event)">
        <div class="modal__head">
          <h2 id="nt-title">New template</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          <div class="field">
            <label class="flabel" for="nt-name">Name <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" id="nt-name" autocomplete="off" maxlength="200" [value]="name()" (input)="typed($event)" [attr.aria-invalid]="nameError() ? 'true' : null" [attr.aria-describedby]="nameError() ? 'nt-name-err nt-name-h' : 'nt-name-h'" />
            <p class="help" id="nt-name-h">What people pick when they add a record, such as “Cloud Service”. No two active templates share a name.</p>
            @if (nameError(); as error) {
              <p class="ferror" id="nt-name-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
          <fieldset class="kindpick">
            <legend class="flabel">For <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></legend>
            <label class="rplate"><input type="radio" name="nt-kind" value="system" [checked]="kind() === 'system'" (change)="kind.set('system')" /><b><app-icon name="systems" />Systems</b><small>Things people look up: each has a class, an owner and review dates, and is listed under Systems.</small></label>
            <label class="rplate"><input type="radio" name="nt-kind" value="component" [checked]="kind() === 'component'" (change)="kind.set('component')" /><b><app-icon name="layers" />Components</b><small>Parts of a system, such as a feed, a job or a database. Each has its own page under its system.</small></label>
          </fieldset>
          <p class="help">The kind can’t change later.</p>
          <app-template-starts />
          <p class="help">Every record has the core fields, so search, the on-call summary and the dashboard can rely on them. You can relabel them, not remove them. Add the rest in the editor.</p>
        </div>
        <div class="modal__foot">
          <p class="help">It opens as a draft until you publish version 1.</p>
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() ? 'true' : null"><app-icon name="plus" />{{ busy() ? 'Creating…' : 'Create draft' }}</button>
        </div>
      </form>
    </dialog>
  `,
  styles: `
    .kindpick { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-2); border: 0; padding: 0; margin: 0; min-width: 0; }
    .kindpick > legend { padding: 0; margin-bottom: var(--s-2); float: left; width: 100%; grid-column: 1 / -1; }
    .rplate b .ico { color: var(--c-steel); }
    .rplate { position: relative; display: flex; flex-direction: column; gap: var(--s-1); padding: var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; }
    .rplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .rplate b { display: flex; align-items: center; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .rplate b::after { content: ''; margin-left: auto; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
    .rplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .rplate:hover { border-color: var(--c-ink); }
    .rplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .rplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .rplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .modal__foot .help { margin-right: auto; }
    @media (max-width: 760px) { .kindpick { grid-template-columns: minmax(0, 1fr); } }
    @media (forced-colors: active) {
      .rplate:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      .rplate:has(input:checked) b::after { forced-color-adjust: none; background: Highlight; border-color: Highlight; }
    }
    @media (max-width: 520px) {
      .modal__foot .help { width: 100%; }
      .modal__foot .btn { flex: 1 1 auto; }
    }
  `,
})
export class NewTemplateDialog {
  private readonly api = inject(TemplatesApi);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** The new template's id: its draft opens. */
  readonly created = output<string>();
  readonly closed = output();

  protected readonly name = signal('');
  protected readonly kind = signal<TemplateAppliesTo>('system');
  protected readonly nameError = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLInputElement>('#nt-name')?.focus();
    });
  }

  protected typed(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
    this.nameError.set(null);
  }

  protected async create(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    const name = this.name().trim();
    if (!name) {
      this.refuse('Enter a name.');
      return;
    }

    this.busy.set(true);
    this.problem.set(null);
    try {
      const editor = await this.api.create(name, this.kind());
      this.toasts.show(`${editor.template.name} created as a draft. Publish version 1 to offer it.`);
      this.created.emit(editor.template.id);
      this.dialog().nativeElement.close();
    } catch (error) {
      const errors = validationErrors(error);
      if (errors?.['name']?.[0]) {
        this.refuse(errors['name'][0]);
      } else {
        this.problem.set(actionFailure(error, 'create templates'));
      }
    } finally {
      this.busy.set(false);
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

  private refuse(message: string): void {
    this.nameError.set(message);
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLInputElement>('#nt-name')?.focus(), { injector: this.injector });
  }
}
