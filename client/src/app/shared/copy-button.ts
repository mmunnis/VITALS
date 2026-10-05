import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Icon } from './icon';
import { ToastService } from './toast.service';

/** A small icon button that copies a value (a host name, a URL) and says so in a toast. */
@Component({
  selector: 'app-copy-button',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button class="copy" type="button" [attr.aria-label]="'Copy ' + label()" (click)="copy()">
      <app-icon name="copy" size="xs" />
    </button>
  `,
})
export class CopyButton {
  private readonly toasts = inject(ToastService);

  readonly value = input.required<string>();

  /**
   * What the button copies, as its name says it ("Copy production URL"). Required, and never the value itself: a
   * copied value (a password, say) must not land in a toast or an aria-label.
   */
  readonly label = input.required<string>();

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.value());
      this.toasts.show(`Copied ${this.label()}.`);
    } catch {
      this.toasts.show('Couldn’t copy. Select the text and copy it instead.');
    }
  }
}
