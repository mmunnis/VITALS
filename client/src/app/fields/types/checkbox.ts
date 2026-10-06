import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import type { FieldShape } from '../field-type';

/** A checkbox: Yes (with the sample's lit lamp) or No. */
@Component({
  selector: 'app-checkbox-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (value() === true) {
      <span class="yes">Yes</span>
    } @else {
      No
    }
  `,
})
export class CheckboxDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();
}
