import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';

const format = new Intl.NumberFormat('en-US', { maximumFractionDigits: 20 });

/** A number, grouped as people read it: 2,100. */
@Component({
  selector: 'app-number-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="num">{{ shown() }}</span>`,
  styles: `.num { font-variant-numeric: tabular-nums; }`,
})
export class NumberDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly shown = computed(() => {
    const value = this.value();
    return typeof value === 'number' ? format.format(value) : String(value ?? '');
  });
}
