import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { apiBase, type Attachment } from '../../api/types';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { RecordContext } from '../record-context';
import { asArray, asRecord, text } from '../values';

/** "184 KB", "2.4 MB". */
export function fileSize(bytes: number): string {
  return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** "PNG" for harbor-architecture.png. */
export function fileKind(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 ? fileName.slice(dot + 1).toUpperCase() : 'File';
}

/**
 * One attached file: an image the API serves inline (PNG, JPEG, GIF, WebP) is shown in place with its caption and an
 * "Open full size" link; any other file is a download link with its kind and size. The caption names the image, so the
 * image itself has an empty alt and is not announced twice.
 */
@Component({
  selector: 'app-attachment-file',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let file = attachment();
    @if (file.inline) {
      <figure class="figure">
        <img [src]="url()" alt="" loading="lazy" />
        <figcaption>
          <app-icon name="file" size="xs" /><span class="mono">{{ file.fileName }}</span><span>{{ kind() }} · {{ size() }}</span>
          <a [href]="url()" target="_blank" rel="noopener noreferrer">Open full size<span class="sr-only"> (opens in a new tab)</span></a>
        </figcaption>
      </figure>
    } @else {
      <span class="file">
        <app-icon name="file" size="xs" /><a [href]="url()" download>{{ file.fileName }}</a><span class="muted">{{ kind() }} · {{ size() }}</span>
      </span>
    }
  `,
})
export class AttachmentFile {
  readonly attachment = input.required<Attachment>();

  protected readonly url = computed(() => `${apiBase}/attachments/${this.attachment().id}`);
  protected readonly kind = computed(() => fileKind(this.attachment().fileName));
  protected readonly size = computed(() => fileSize(this.attachment().sizeBytes));
}

/** An attachment field: each of its files, found among the record's attachments. */
@Component({
  selector: 'app-attachment-display',
  imports: [AttachmentFile],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (context) {
      <div class="att-field">
        @for (file of files(); track file.id) {
          @if (file.attachment; as attachment) {
            <app-attachment-file [attachment]="attachment" />
          } @else {
            <span class="muted">A file that is no longer attached to this record</span>
          }
        }
      </div>
    } @else {
      <span class="muted">These files can’t be shown outside a record page</span>
    }
  `,
})
export class AttachmentDisplay {
  protected readonly context = inject(RecordContext, { optional: true });

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly files = computed(() => {
    const attachments = this.context?.attachments() ?? [];
    return asArray(asRecord(this.value())?.['attachmentIds'])
      .map((id) => text(id))
      .filter((id): id is string => id !== null)
      .map((id) => ({ id, attachment: attachments.find((a) => a.id.toLowerCase() === id.toLowerCase()) }));
  });
}
