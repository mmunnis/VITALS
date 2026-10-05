import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';
import { settingsOf, text } from '../values';

/** Text. A field marked multiline keeps its line breaks. */
@Component({
  selector: 'app-text-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span [class.pre-line]="multiline()">{{ shown() }}</span>`,
})
export class TextDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly shown = computed(() => text(this.value()) ?? '');
  protected readonly multiline = computed(() => settingsOf(this.field())['multiline'] === true);
}
