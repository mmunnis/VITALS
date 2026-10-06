import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import type { Upload } from '../../records/attachments/uploads';
import { UploadLimitsService, UploadQueue } from '../../records/attachments/uploads';
import { Intake } from '../../records/attachments/intake';
import { kindName, plateCode } from '../../records/attachments/files';
import { formatShortDay } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { EditContext } from '../edit-context';
import { fileSize } from '../types/attachment';
import { asArray, asRecord } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, item, messagesOf, part } from './editor-base';

/**
 * The files an attachment field holds (`{ attachmentIds }`; the approved sample uploads.html): each with its kind and
 * size and a way to take it out of the field (it stays in the record's attachments), a drop bay that uploads new files
 * to the record at once and puts them in the field (spec 2 section 9: discarding the edit leaves them in the record's
 * Attachments), and a choice among the files the record already has. An id the record has no file for is kept, and
 * said so, until it is taken out.
 */
@Component({
  selector: 'app-attachment-editor',
  imports: [FieldErrorsView, FieldMarksView, Icon, Intake],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local" role="group" [attr.aria-labelledby]="id + '-l'" [attr.aria-describedby]="describedBy()">
      <span class="flabel" [id]="id + '-l'">{{ ariaLabel() ?? field().label }}<app-field-marks [marks]="marks()" /></span>
      <div class="attfield">
        @if (mine().length > 0) {
          <app-intake [uploads]="mine()" [label]="'Uploading into ' + field().label" />
        }
        @if (held().length > 0) {
          <ul class="files" [attr.aria-label]="'Files in ' + field().label">
            @for (file of held(); track file.id; let i = $index) {
              <li>
                <span class="ftype" [class.ftype--img]="file.inline" aria-hidden="true">{{ file.code }}</span>
                <span>
                  <span class="file__name">{{ file.name }}</span>
                  <span class="file__meta">
                    @if (file.meta) {
                      <span>{{ file.meta }}</span>
                    }
                    @if (file.added) {
                      <span>{{ file.added }}</span>
                    }
                  </span>
                  <app-field-errors [for]="id + '-' + i + '-err'" [errors]="file.errors" />
                </span>
                <span class="file__act">
                  <button class="btn btn--sm btn--quiet" type="button" [attr.aria-label]="'Remove ' + file.name + ' from ' + field().label" (click)="toggle(file.id, false)"><app-icon name="x" size="xs" />Remove</button>
                </span>
              </li>
            }
          </ul>
        }
        <div class="bay bay--field" [class.is-over]="over()" (dragenter)="dragOver($event)" (dragover)="dragOver($event)" (dragleave)="over.set(false)" (drop)="drop($event)">
          <span class="bay__slot" aria-hidden="true"><app-icon name="upload" size="xs" /></span>
          <span class="bay__txt">
            <strong>Drop files here</strong>
            <span>@if (limit(); as limit) {Up to {{ limit }} each. }They upload now; the field keeps them when you save.</span>
          </span>
          <span class="bay__act">
            <button class="btn btn--sm" type="button" (click)="picker.click()"><app-icon name="plus" size="xs" />Add files<span class="sr-only"> to {{ field().label }}</span></button>
          </span>
          <input #picker type="file" multiple hidden tabindex="-1" aria-hidden="true" (change)="picked($event)" />
        </div>
        @if (others().length > 0) {
          <div class="attfield__act">
            <button class="btn btn--sm" type="button" [attr.aria-expanded]="choosing()" [attr.aria-controls]="id + '-choices'" (click)="choosing.set(!choosing())">
              <app-icon name="file" size="xs" />Choose from {{ context.recordName() }}’s attachments
            </button>
          </div>
          @if (choosing()) {
            <ul class="choices" [id]="id + '-choices'">
              @for (file of others(); track file.id) {
                <li>
                  <label class="check">
                    <input type="checkbox" (change)="toggle(file.id, true)" />
                    <span>{{ file.name }} <small>{{ file.size }}</small></span>
                  </label>
                </li>
              }
            </ul>
          }
        }
      </div>
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <p class="help" [id]="id + '-keep'">Removing a file here keeps it in {{ context.recordName() || 'the record' }}’s attachments.</p>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class AttachmentEditor extends FieldEditorBase {
  protected readonly context = inject(EditContext);
  protected readonly uploads = inject(UploadQueue);
  private readonly limits = inject(UploadLimitsService);
  private readonly pickerInput = viewChild<ElementRef<HTMLInputElement>>('picker');

  protected readonly over = signal(false);
  protected readonly choosing = signal(false);
  protected readonly limit = computed(() => this.limits.value()?.maxSizeText ?? null);

  private readonly ids = computed(() => asArray(asRecord(this.control()().value())?.['attachmentIds']).filter((id): id is string => typeof id === 'string'));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly describedBy = computed(() =>
    describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, `${this.id}-keep`, this.errors().length > 0 && `${this.id}-err`),
  );

  /** This field's uploads on their way in. */
  protected readonly mine = computed(() => this.uploads.uploads().filter((u) => u.target === this.id && u.state !== 'done'));

  /** The files the field holds, in its order: the record's files, and any id the record has no file for. */
  protected readonly held = computed(() => {
    const list = part(this.control(), 'attachmentIds');
    return this.ids().map((id, index) => {
      const file = this.context.attachments().find((a) => a.id.toLowerCase() === id.toLowerCase());
      return {
        id,
        name: file?.fileName ?? `A file this record no longer has (${id})`,
        code: file ? plateCode(file.fileName) : '?',
        inline: file?.inline ?? false,
        meta: file ? `${kindName(file.fileName)} · ${fileSize(file.sizeBytes)}` : null,
        added: file ? `Added ${formatShortDay(file.uploadedAt.slice(0, 10))} by ${file.uploadedBy}` : null,
        errors: list ? messagesOf(item(list, index)) : [],
      };
    });
  });

  /** The record's files the field doesn't hold yet. */
  protected readonly others = computed(() =>
    this.context
      .attachments()
      .filter((file) => !this.ids().some((id) => id.toLowerCase() === file.id.toLowerCase()))
      .map((file) => ({ id: file.id, name: file.fileName, size: fileSize(file.sizeBytes) })),
  );

  constructor() {
    super();
    // A file this field uploaded joins the field as soon as the record has it.
    const stop = this.uploads.onAdded((upload: Upload) => {
      if (upload.target === this.id && upload.attachment) {
        this.toggle(upload.attachment.id, true);
      }
    });
    inject(DestroyRef).onDestroy(stop);
  }

  protected toggle(id: string, hold: boolean): void {
    const others = this.ids().filter((held) => held.toLowerCase() !== id.toLowerCase());
    this.control()().value.update((value) => ({ ...asRecord(value), attachmentIds: hold ? [...others, id] : others }));
    if (hold) {
      this.choosing.set(false);
    }
  }

  protected picked(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.uploads.add(this.context.recordId(), input.files, this.id);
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
    const files = event.dataTransfer?.files;
    if (files && files.length > 0) {
      this.uploads.add(this.context.recordId(), files, this.id);
    }
  }

  /** Opens the file chooser (for tests and the page). */
  choose(): void {
    this.pickerInput()?.nativeElement.click();
  }
}
