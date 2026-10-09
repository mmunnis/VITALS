import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../../shared/icon';
import type { PlacedProblem, Settings } from './draft-model';
import { numberOf, problemAt, withSetting } from './settings-words';

/** A text's settings (TextSettings): the longest it may be (1 to 4,000; empty is 4,000) and whether it takes several lines. */
@Component({
  selector: 'app-text-settings',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field">
      <label class="flabel" for="p-max">Longest <small>Optional</small></label>
      <span class="affix affix--num">
        <input class="input" id="p-max" type="number" min="1" max="4000" step="1" placeholder="4000" [value]="settings()?.['maxLength'] ?? ''" (input)="max($event)" [attr.aria-invalid]="problem() ? 'true' : null" [attr.aria-describedby]="(problem() ? 'p-max-err ' : '') + 'p-max-h'" />
        <span class="affix__end">characters</span>
      </span>
      @if (problem(); as p) {
        <p class="ferror" id="p-max-err"><app-icon name="alert" size="xs" /><span>{{ p }}</span></p>
      }
      <p class="help" id="p-max-h">1 to 4,000. Empty means 4,000. Longer values already on records are kept, and their edit page asks for them to be shortened.</p>
    </div>
    <label class="check">
      <input type="checkbox" id="p-multi" [checked]="settings()?.['multiline'] === true" (change)="lines($event)" />
      <span>Several lines<small>A taller box on the edit page, for notes and steps.</small></span>
    </label>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-4); }
    .affix--num { max-width: 180px; }
    .affix--num .input { text-align: right; font-variant-numeric: tabular-nums; }
    .help, .check small { font-size: var(--fs-xs); }
  `,
})
export class TextSettings {
  readonly settings = input<Settings | null>(null);
  readonly problems = input<readonly PlacedProblem[]>([]);
  /** Where these settings are under the field ("settings", or "settings.itemSettings" for a list's items). */
  readonly at = input('settings');
  readonly changed = output<Settings | null>();

  protected readonly problem = computed(() => problemAt(this.problems(), `${this.at()}.maxLength`));

  protected max(event: Event): void {
    this.changed.emit(withSetting(this.settings(), 'maxLength', numberOf((event.target as HTMLInputElement).value)));
  }

  protected lines(event: Event): void {
    this.changed.emit(withSetting(this.settings(), 'multiline', (event.target as HTMLInputElement).checked));
  }
}
