import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CopyButton } from '../../shared/copy-button';
import type { FieldShape } from '../field-type';
import { text } from '../values';

/**
 * A host name on an asset tag ("HOST | sftp.northwind.example"), with a copy button. A field about aliases ("DNS
 * aliases") tags its names ALIAS, as the database server sample does.
 */
@Component({
  selector: 'app-host-name-display',
  imports: [CopyButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="hostcell">
      <span class="atag"><span class="atag__k" aria-hidden="true">{{ tag() }}</span><span class="atag__v">{{ host() }}</span></span>
      <app-copy-button [value]="host()" label="host name" />
    </span>
  `,
})
export class HostNameDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  protected readonly host = computed(() => text(this.value()) ?? '');
  protected readonly tag = computed(() => (/alias/i.test(this.field().label) ? 'ALIAS' : 'HOST'));
}
