import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import type { FieldShape } from '../field-type';
import { text } from '../values';

/** An IP address, in mono, with a copy button. */
@Component({
  selector: 'app-ip-address-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="hostcell"><span class="mono">{{ ip() }}</span><app-copy-button [value]="ip()" label="IP address" /></span>`,
})
export class IpAddressDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly ip = computed(() => text(this.value()) ?? '');
}
