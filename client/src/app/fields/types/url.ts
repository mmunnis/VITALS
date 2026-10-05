import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { safeLink } from '../links';
import { member, text } from '../values';

/**
 * A link: its label (or address). Only http, https and mailto addresses become links (safeLink); web addresses open
 * in a new tab without telling the other site where the reader came from. Any other address is shown as text.
 */
@Component({
  selector: 'app-url-display',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (link(); as link) {
      @if (link.external) {
        <a class="ext" [href]="link.href" target="_blank" rel="noopener noreferrer">{{ label() }}<app-icon name="ext" size="xs" /><span class="sr-only"> (opens in a new tab)</span></a>
      } @else {
        <a [href]="link.href">{{ label() }}</a>
      }
    } @else {
      <span>{{ label() }}</span>
      @if (label() !== url()) {
        <span class="mono muted"> {{ url() }}</span>
      }
    }
  `,
})
export class UrlDisplay {
  readonly value = input<unknown>();
  readonly field = input.required<FieldShape>();

  /** The address: the value's url, or the value itself when it was stored as a plain string. */
  protected readonly url = computed(() => member(this.value(), 'url') ?? text(this.value()) ?? '');
  protected readonly label = computed(() => member(this.value(), 'label') ?? this.url());
  protected readonly link = computed(() => safeLink(this.url()));
}
