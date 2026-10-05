import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import type { FieldShape } from '../field-type';
import { prepareRichText } from '../rich-text';

/** Rich text, as the server sanitized it, with attachment images in place (prepareRichText) and Angular's sanitizer on top. */
@Component({
  selector: 'app-rich-text-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="rte" [innerHTML]="html()"></div>`,
})
export class RichTextDisplay {
  private readonly document = inject(DOCUMENT);

  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly html = computed(() => {
    const value = this.value();
    return typeof value === 'string' ? prepareRichText(value, this.document) : '';
  });
}
