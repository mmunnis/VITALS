import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf } from './editor-base';

/** A number, whole or decimal. The field's limits (settings `min` and `max`) are checked by the server on save. */
@Component({
  selector: 'app-number-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input class="input" type="number" step="any" [formField]="number()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <label class="flabel" [for]="id">{{ field().label }}<app-field-marks [marks]="marks()" /></label>
        <input class="input" type="number" step="any" [id]="id" [formField]="number()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" />
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class NumberEditor extends FieldEditorBase {
  protected readonly number = computed(() => as<number | null>(this.control()));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.invalid() && `${this.id}-err`));
}
