import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { PlacedProblem, Settings } from './draft-model';
import { numberOf, problemAt, withSetting } from './settings-words';

/** A number's settings (NumberSettings): its smallest and largest, either left empty for no limit. */
@Component({
  selector: 'app-number-settings',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pair">
      <div class="field">
        <label class="flabel" for="p-min">Smallest</label>
        <input class="input input--num" id="p-min" type="number" step="any" placeholder="No limit" [value]="settings()?.['min'] ?? ''" (input)="set('min', $event)" [attr.aria-invalid]="problem() ? 'true' : null" [attr.aria-describedby]="problem() ? 'p-min-err' : null" />
      </div>
      <div class="field">
        <label class="flabel" for="p-maxn">Largest</label>
        <input class="input input--num" id="p-maxn" type="number" step="any" placeholder="No limit" [value]="settings()?.['max'] ?? ''" (input)="set('max', $event)" [attr.aria-invalid]="problem() ? 'true' : null" [attr.aria-describedby]="problem() ? 'p-min-err' : null" />
      </div>
    </div>
    @if (problem(); as p) {
      <p class="ferror" id="p-min-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
    }
    <p class="help">Leave either one empty for no limit. A value already outside the range is kept, and its edit page asks for a new one.</p>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); }
    .pair { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-3); }
    .input--num { max-width: 136px; text-align: right; font-variant-numeric: tabular-nums; }
    .help { font-size: var(--fs-xs); }
  `,
})
export class NumberSettings {
  readonly settings = input<Settings | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly problem = computed(() => problemAt(this.problems(), 'settings.min') ?? problemAt(this.problems(), 'settings.max'));

  protected set(name: 'min' | 'max', event: Event): void {
    this.changed.emit(withSetting(this.settings(), name, numberOf((event.target as HTMLInputElement).value)));
  }
}
