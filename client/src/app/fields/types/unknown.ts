import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldShape } from '../field-type';

/**
 * A value whose type this version of VITALS doesn't know (after a downgrade, say): shown as it is stored, read-only,
 * with a note, rather than failing the page (spec 1, 4.4).
 */
@Component({
  selector: 'app-unknown-display',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <pre class="raw">{{ json() }}</pre>
    <p class="help">This version of VITALS doesn’t know the field type “{{ field().type }}”, so the value is shown as it is stored.</p>
  `,
})
export class UnknownDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly json = computed(() => JSON.stringify(this.value(), null, 2));
}
