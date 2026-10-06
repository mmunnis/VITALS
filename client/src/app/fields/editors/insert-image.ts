import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { apiBase } from '../../api/types';
import { Intake } from '../../records/attachments/intake';
import { INLINE, extensionOf, kindName } from '../../records/attachments/files';
import { type Upload, UploadLimitsService, UploadQueue } from '../../records/attachments/uploads';
import { Icon } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { fileSize } from '../types/attachment';
import { uniqueId } from '../values';

/** The image to put in the text: one of the record's files, and what it shows. */
export interface ChosenImage {
  readonly id: string;
  readonly alt: string;
}

/** What an image upload may be: the four types the API shows in place. */
const ACCEPT = 'image/png,image/jpeg,image/gif,image/webp';

const IMAGES_ONLY = 'Choose a PNG, JPEG, GIF or WebP image.';

/**
 * "Insert image" (the approved sample uploads.html): one of the record's images, or a new one uploaded to the record
 * (it joins the record's attachments too, and is chosen once it is in), with alt text, which is required (spec 2
 * section 9). It offers only the record's own files (`attachment:{id}`); that an `attachment:` image in pasted text or
 * sent to the API belongs to the record isn't checked yet (carried from the Foundation).
 */
@Component({
  selector: 'app-insert-image',
  imports: [Icon, Intake],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `:host { display: contents; }`,
  template: `
    <dialog class="modal" #dialog [attr.aria-labelledby]="id + '-title'" [attr.aria-describedby]="id + '-lede'">
      <form novalidate (submit)="insert($event)">
        <div class="modal__head">
          <h2 [id]="id + '-title'">Insert image</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede" [id]="id + '-lede'">Into <strong>{{ field() }}</strong>, where your cursor is. Pick one of {{ owner() }} images, or upload a new one.</p>
          @if (images().length > 0) {
            <fieldset class="thumbs" [attr.aria-describedby]="imageError() ? id + '-pick-err' : null">
              <legend class="flabel">{{ owner() }} images</legend>
              @for (image of images(); track image.id) {
                <label class="thumb">
                  <img [src]="image.url" alt="" loading="lazy" />
                  <input type="radio" [name]="id + '-image'" [value]="image.id" [checked]="chosen() === image.id" [attr.aria-describedby]="id + '-' + image.id + '-m'" (change)="choose(image.id)" />
                  <span class="thumb__cap">
                    <span class="thumb__name">{{ image.name }}</span>
                    <span class="thumb__lamp" aria-hidden="true"></span>
                    <span class="thumb__meta" [id]="id + '-' + image.id + '-m'">{{ image.meta }}</span>
                  </span>
                </label>
              }
            </fieldset>
            <p class="orline" aria-hidden="true">or</p>
          }
          @if (mine().length > 0) {
            <app-intake [uploads]="mine()" label="Uploading the image" />
          }
          <div class="bay bay--field" [class.is-over]="over()" (dragenter)="dragOver($event)" (dragover)="dragOver($event)" (dragleave)="over.set(false)" (drop)="drop($event)">
            <span class="bay__slot" aria-hidden="true"><app-icon name="image" /></span>
            <span class="bay__txt">
              <strong>Drop an image here</strong>
              <span>PNG, JPEG, GIF or WebP@if (limit(); as limit) {, up to {{ limit }}}. It’s added to {{ owner() }} attachments too.</span>
            </span>
            <span class="bay__act"><button class="btn btn--sm" type="button" (click)="picker.click()"><app-icon name="upload" size="xs" />Upload image</button></span>
            <input #picker type="file" [accept]="accept" hidden tabindex="-1" aria-hidden="true" (change)="picked($event)" />
          </div>
          @if (imageError(); as error) {
            <p class="ferror" [id]="id + '-pick-err'"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
          }
          <div class="field">
            <label class="flabel" [for]="id + '-alt'">Alt text <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></label>
            <input class="input" #alt [id]="id + '-alt'" autocomplete="off" [attr.aria-invalid]="altError() ? true : null" [attr.aria-describedby]="id + '-alt-help' + (altError() ? ' ' + id + '-alt-err' : '')" (input)="altError.set(null)" />
            <p class="help" [id]="id + '-alt-help'">Read out to people who can’t see the image. Say what it shows, for example “Rule RIV-HR-SFTP allows port 22 to sftp.northwind.example”.</p>
            @if (altError(); as error) {
              <p class="ferror" [id]="id + '-alt-err'"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit"><app-icon name="image" />Insert image</button>
        </div>
      </form>
    </dialog>
  `,
})
export class InsertImage {
  private readonly context = inject(EditContext);
  protected readonly uploads = inject(UploadQueue);
  private readonly limits = inject(UploadLimitsService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly altInput = viewChild.required<ElementRef<HTMLInputElement>>('alt');

  /** The rich-text field the image goes into ("Long description"). */
  readonly field = input.required<string>();

  /** The person chose an image and described it. */
  readonly inserted = output<ChosenImage>();

  protected readonly id = uniqueId('img');
  protected readonly accept = ACCEPT;
  protected readonly chosen = signal<string | null>(null);
  protected readonly over = signal(false);
  protected readonly imageError = signal<string | null>(null);
  protected readonly altError = signal<string | null>(null);
  protected readonly limit = computed(() => this.limits.value()?.maxSizeText ?? null);

  /** "Harbor HR’s". */
  protected readonly owner = computed(() => `${this.context.recordName() || 'The record'}’s`);

  /** The record's images, newest first, as the API lists them. */
  protected readonly images = computed(() =>
    this.context
      .attachments()
      .filter((file) => file.inline && INLINE.has(extensionOf(file.fileName)))
      .map((file) => ({ id: file.id, name: file.fileName, url: `${apiBase}/attachments/${file.id}`, meta: `${kindName(file.fileName)} · ${fileSize(file.sizeBytes)}` })),
  );

  /** This dialog's upload on its way in. */
  protected readonly mine = computed(() => this.uploads.uploads().filter((u) => u.target === this.id && u.state !== 'done'));

  constructor() {
    const stop = this.uploads.onAdded((upload: Upload) => {
      if (upload.target === this.id && upload.attachment) {
        if (upload.attachment.inline) {
          this.choose(upload.attachment.id);
        } else {
          this.imageError.set(`${upload.file.name} is in ${this.owner()} attachments, but it can’t be shown in the text. ${IMAGES_ONLY}`);
        }
      }
    });
    inject(DestroyRef).onDestroy(stop);
  }

  open(): void {
    this.chosen.set(null);
    this.imageError.set(null);
    this.altError.set(null);
    this.altInput().nativeElement.value = '';
    this.dialog().nativeElement.showModal();
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('.thumb input, .bay button')?.focus(), { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected choose(id: string): void {
    this.chosen.set(id);
    this.imageError.set(null);
  }

  protected picked(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.upload([...input.files]);
    }

    input.value = '';
  }

  protected dragOver(event: DragEvent): void {
    if (event.dataTransfer?.types.includes('Files')) {
      event.preventDefault();
      this.over.set(true);
    }
  }

  protected drop(event: DragEvent): void {
    event.preventDefault();
    this.over.set(false);
    const files = [...(event.dataTransfer?.files ?? [])];
    if (files.length > 0) {
      this.upload(files);
    }
  }

  /** Uploads one image to the record; anything else is refused here, before it is sent. */
  private upload(files: readonly File[]): void {
    const file = files[0]!;
    if (files.length > 1) {
      this.imageError.set('One image at a time. Drop or choose just one.');
    } else if (!INLINE.has(extensionOf(file.name))) {
      this.imageError.set(`${file.name} isn’t an image the text can show. ${IMAGES_ONLY}`);
    } else {
      this.imageError.set(null);
      this.uploads.add(this.context.recordId(), [file], this.id);
    }
  }

  protected insert(event: Event): void {
    event.preventDefault();
    const id = this.chosen();
    const alt = this.altInput().nativeElement.value.trim();
    this.imageError.set(id ? null : 'Choose an image, or upload one.');
    this.altError.set(alt ? null : 'Describe the image for people who can’t see it.');
    if (!id) {
      this.dialog().nativeElement.querySelector<HTMLElement>('.thumb input, .bay button')?.focus();
      return;
    }

    if (!alt) {
      this.altInput().nativeElement.focus();
      return;
    }

    this.close();
    this.inserted.emit({ id, alt });
  }
}
