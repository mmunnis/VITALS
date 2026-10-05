import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../shared/icon';

/**
 * A secret's value. VITALS never sends a stored value with the record: the page only knows whether one is stored.
 * Readers see "Value stored"; revealing it (Editors and Administrators) comes with the record page.
 */
@Component({
  selector: 'app-secret-value',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (hasStoredValue()) {
      <span class="stag stag--quiet"><span><app-icon name="lock" size="xs" />Value stored</span></span>
      <p class="logged">Editors and administrators can reveal it.</p>
    } @else {
      <span class="muted">No value stored in VITALS.</span>
    }
  `,
})
export class SecretValue {
  /** The secret field's key and the secret's own id: the address of its stored value. */
  readonly fieldKey = input.required<string>();
  readonly valueId = input.required<string>();
  readonly name = input.required<string>();
  readonly hasStoredValue = input(false);
}
