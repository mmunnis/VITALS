import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { FieldShape } from '../field-type';

/** A checkbox: Yes or No. */
@Component({
  selector: 'app-checkbox-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `{{ value() === true ? 'Yes' : 'No' }}`,
})
export class CheckboxDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();
}
