import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Attachment, RecordResponse } from '../../api/types';
import { Icon } from '../../shared/icon';
import { actionFailure, conflictOf, isNotFound } from '../../shared/problems';
import { AttachmentsService } from './attachments.service';
import type { ShownFile } from './attachments-panel';

/**
 * Deleting a file (the approved sample uploads.html): "Delete this file?" when nothing on the record uses it, with
 * Cancel focused; otherwise "This file is in use", saying where, with a way to the edit page to take it out first (the
 * API refuses to delete a file the record still uses).
 */
@Component({
  selector: 'app-delete-file-dialog',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `:host { display: contents; }`,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="del-title" aria-describedby="del-lede" (close)="closed()">
      <form (submit)="remove($event)">
        <div class="modal__head">
          <h2 id="del-title">{{ inUse() ? 'This file is in use' : 'Delete this file?' }}</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        @if (file(); as f) {
          <div class="modal__body">
            <ul class="files">
              <li>
                <span class="ftype" [class.ftype--img]="f.attachment.inline" aria-hidden="true">{{ f.code }}</span>
                <span>
                  <span class="file__name">{{ f.attachment.fileName }}</span>
                  <span class="file__meta"><span>{{ f.kind }} · {{ f.size }}</span><span>{{ f.added }}</span></span>
                </span>
              </li>
            </ul>
            @if (problem(); as problem) {
              <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
            }
            @if (inUse()) {
              <p class="modal__lede" id="del-lede">{{ record().name }} still uses {{ f.attachment.fileName }}, so it can’t be deleted. Take it out of {{ usedIn() }}, save the record, then delete the file.</p>
              <ul class="plist" aria-label="Where it is used">
                @for (use of f.uses; track use.fieldKey) {
                  <li>
                    <a [routerLink]="editLink()" (click)="close()"><span class="chgpath">{{ use.section }}</span>{{ ' ' }}{{ use.label }}</a>
                    <span class="msg">{{ use.how === 'image' ? 'Image in the text' : 'A file in the field' }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="modal__lede" id="del-lede">Nothing on {{ record().name }} uses it. Deleting it removes it for everyone, and it can’t be brought back.</p>
            }
          </div>
        }
        <div class="modal__foot">
          <button class="btn" type="button" #cancel (click)="close()">{{ inUse() ? 'Close' : 'Cancel' }}</button>
          @if (inUse()) {
            <a class="btn btn--primary" [routerLink]="editLink()" (click)="close()"><app-icon name="edit" /><span>Edit {{ file()!.uses.length === 1 ? file()!.uses[0]!.label : record().name }}</span></a>
          } @else {
            <button class="btn btn--danger" type="submit" [attr.aria-disabled]="saving() || null"><app-icon name="trash" />{{ saving() ? 'Deleting…' : 'Delete file' }}</button>
          }
        </div>
      </form>
    </dialog>
  `,
})
export class DeleteFileDialog {
  private readonly service = inject(AttachmentsService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly cancel = viewChild.required<ElementRef<HTMLButtonElement>>('cancel');

  readonly record = input.required<RecordResponse>();

  /** The file was deleted (or someone else deleted it first). */
  readonly deleted = output<Attachment>();

  protected readonly file = signal<ShownFile | null>(null);
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly inUse = computed(() => (this.file()?.uses.length ?? 0) > 0);
  protected readonly usedIn = computed(() => {
    const labels = this.file()?.uses.map((u) => u.label) ?? [];
    return labels.length <= 1 ? (labels[0] ?? '') : `${labels.slice(0, -1).join(', ')} and ${labels.at(-1)}`;
  });

  protected readonly editLink = computed(() => ['/', this.record().kind === 'system' ? 'systems' : 'components', this.record().id, 'edit']);

  open(file: ShownFile): void {
    this.file.set(file);
    this.problem.set(null);
    this.dialog().nativeElement.showModal();
    this.cancel().nativeElement.focus();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.saving.set(false);
  }

  protected async remove(event: Event): Promise<void> {
    event.preventDefault();
    const file = this.file();
    if (!file || this.inUse() || this.saving()) {
      return;
    }

    this.saving.set(true);
    try {
      await this.service.delete(file.attachment.id);
      this.close();
      this.deleted.emit(file.attachment);
    } catch (error) {
      if (isNotFound(error)) {
        this.close();
        this.deleted.emit(file.attachment);
      } else {
        this.problem.set(conflictOf(error)?.title ?? actionFailure(error, 'delete files'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
