import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { apiBase, type Attachment, type RecordResponse } from '../../api/types';
import { fileSize } from '../../fields/types/attachment';
import { formatShortDay } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { type FileUse, INLINE, extensionOf, fileUses, kindName, plateCode } from './files';
import { Intake } from './intake';
import { type Upload, UploadLimitsService, UploadQueue } from './uploads';

/** A file as the panel shows it. */
export interface ShownFile {
  readonly attachment: Attachment;
  readonly url: string;
  readonly code: string;
  readonly kind: string;
  readonly size: string;
  readonly added: string;
  readonly uses: readonly FileUse[];
}

/**
 * A record's Attachments panel (spec 2 section 3, "2c"; the approved sample uploads.html): a drop bay with "Add files"
 * (Editors, on an active record), the files on their way in, then the record's images shown as they are and its other
 * files to download, each saying where the record uses it. Deleting asks first, and a file still in use says where
 * instead. A file that couldn't be moved into the database (the multi-server spec, 3.2) is listed with the files, as
 * unavailable, with nothing to open or download, until an editor uploads it again.
 */
@Component({
  selector: 'app-attachments-panel',
  imports: [Icon, Intake],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="att">
      @if (canEdit()) {
        <div class="bay" [class.is-over]="over() > 0" (dragenter)="dragOver($event)" (dragover)="dragOver($event)" (dragleave)="dragLeave($event)" (drop)="drop($event)">
          <span class="bay__slot" aria-hidden="true"><app-icon name="upload" /></span>
          <span class="bay__txt">
            <strong>{{ over() > 0 ? 'Release to attach ' + (over() === 1 ? '1 file' : over() + ' files') + ' to ' + record().name : 'Drop files here to attach them' }}</strong>
            <span>Images (PNG, JPEG, GIF, WebP) show on this page; other files are downloads.@if (limit(); as limit) { Up to {{ limit }} each.}</span>
          </span>
          <span class="bay__act">
            <button class="btn btn--sm" type="button" (click)="picker.click()"><app-icon name="plus" size="xs" />Add files</button>
          </span>
          <input #picker type="file" multiple hidden tabindex="-1" aria-hidden="true" (change)="picked($event)" />
        </div>
      }
      @if (mine().length > 0) {
        <app-intake [uploads]="mine()" [heading]="'Adding files to ' + record().name" />
      }
      @if (images().length > 0) {
        <div class="att__k"><span class="label">Images</span><span class="help">Shown here as they are</span></div>
        <div class="gallery">
          @for (file of images(); track file.attachment.id; let first = $first) {
            <figure class="figure" [class.figure--wide]="first" [class.is-new]="fresh().has(file.attachment.id)" [id]="'file-' + file.attachment.id">
              <img [src]="file.url" alt="" loading="lazy" />
              <figcaption>
                <span class="ftype ftype--img ftype--sm" aria-hidden="true">{{ file.code }}</span>
                <span class="mono">{{ file.attachment.fileName }}</span>
                <span>{{ file.kind }} · {{ file.size }}</span>
                @for (use of file.uses; track use.fieldKey) {
                  <span class="uses"><app-icon name="link" size="xs" />Used in {{ use.label }}</span>
                }
                <span class="figure__end">
                  <a [href]="file.url" target="_blank" rel="noopener noreferrer">Open full size<span class="sr-only"> {{ file.attachment.fileName }} (opens in a new tab)</span></a>
                  @if (canEdit()) {
                    <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Delete ' + file.attachment.fileName" (click)="remove.emit(file)"><app-icon name="trash" /></button>
                  }
                </span>
              </figcaption>
            </figure>
          }
        </div>
      }
      @if (others().length > 0) {
        <div class="att__k"><span class="label">Files</span><span class="help">Download to open</span></div>
        <ul class="files" aria-label="Files">
          @for (file of others(); track file.attachment.id) {
            <li [class.is-new]="fresh().has(file.attachment.id)" [id]="'file-' + file.attachment.id">
              <span class="ftype" aria-hidden="true">{{ file.code }}</span>
              <span>
                <span class="file__name">{{ file.attachment.fileName }}</span>
                <span class="file__meta">
                  <span>{{ file.kind }} · {{ file.size }}</span>
                  <span>{{ file.added }}</span>
                  @for (use of file.uses; track use.fieldKey) {
                    <span class="uses"><app-icon name="link" size="xs" />Used in {{ use.label }}</span>
                  }
                </span>
              </span>
              <span class="file__act">
                @if (file.attachment.available) {
                  <a class="btn btn--sm" [href]="file.url" download><app-icon name="download" size="xs" />Download<span class="sr-only"> {{ file.attachment.fileName }}</span></a>
                } @else {
                  <span class="file__gone">File unavailable: upload it again</span>
                }
                @if (canEdit()) {
                  <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Delete ' + file.attachment.fileName" (click)="remove.emit(file)"><app-icon name="trash" /></button>
                }
              </span>
            </li>
          }
        </ul>
      }
      @if (!canEdit() && images().length === 0 && others().length === 0) {
        <p class="muted">No files attached.</p>
      }
    </div>
  `,
})
export class AttachmentsPanel {
  private readonly queue = inject(UploadQueue);
  private readonly limits = inject(UploadLimitsService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly input = viewChild<ElementRef<HTMLInputElement>>('picker');

  readonly record = input.required<RecordResponse>();
  readonly attachments = input.required<readonly Attachment[]>();

  /** Editors on an active record can add and delete files. */
  readonly canEdit = input(false);

  /** A file was added: the page reads the record's files again. */
  readonly added = output<Attachment>();

  /** "Delete" was pressed on a file: the page asks first. */
  readonly remove = output<ShownFile>();

  /** Files just added, shown with the sample's flash. */
  protected readonly fresh = signal<ReadonlySet<string>>(new Set());

  /** How many files are being dragged over the bay. */
  protected readonly over = signal(0);

  /** The size limit, said once it is known. */
  protected readonly limit = computed(() => this.limits.value()?.maxSizeText ?? null);

  /** This record's uploads that the panel itself started (an attachment field shows its own). */
  protected readonly mine = computed(() => this.queue.uploads().filter((u) => u.recordId === this.record().id && u.target === null));

  private readonly shown = computed<ShownFile[]>(() => {
    const uses = fileUses(this.record());
    return this.attachments().map((attachment) => ({
      attachment,
      url: `${apiBase}/attachments/${attachment.id}`,
      code: plateCode(attachment.fileName),
      kind: kindName(attachment.fileName),
      size: fileSize(attachment.sizeBytes),
      added: `Added ${formatShortDay(attachment.uploadedAt.slice(0, 10))} by ${attachment.uploadedBy}`,
      uses: uses.get(attachment.id.toLowerCase()) ?? [],
    }));
  });

  protected readonly images = computed(() => this.shown().filter((f) => f.attachment.available && f.attachment.inline && INLINE.has(extensionOf(f.attachment.fileName))));
  protected readonly others = computed(() => this.shown().filter((f) => !this.images().includes(f)));

  constructor() {
    this.limits.ensure();
    const stop = this.queue.onAdded((upload: Upload) => {
      if (upload.recordId === this.record().id && upload.attachment) {
        this.fresh.update((ids) => new Set([...ids, upload.attachment!.id]));
        this.added.emit(upload.attachment);
        // Once every file is in, the list has done its job.
        if (this.mine().every((u) => u.state === 'done')) {
          this.queue.clear(this.mine().map((u) => u.id));
        }
      }
    });
    inject(DestroyRef).onDestroy(stop);
  }

  protected picked(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.queue.add(this.record().id, input.files);
    }

    input.value = '';
  }

  protected dragOver(event: DragEvent): void {
    if (event.dataTransfer?.types.includes('Files')) {
      event.preventDefault();
      event.dataTransfer.dropEffect = 'copy';
      this.over.set(event.dataTransfer.items.length || 1);
    }
  }

  protected dragLeave(event: DragEvent): void {
    if (!this.host.nativeElement.querySelector('.bay')?.contains(event.relatedTarget as Node | null)) {
      this.over.set(0);
    }
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.over.set(0);
    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.queue.add(this.record().id, files);
    }
  }

  /** Opens the file chooser (the page's "Add files"). */
  choose(): void {
    this.input()?.nativeElement.click();
  }
}
