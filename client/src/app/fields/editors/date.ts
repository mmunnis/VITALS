import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf } from './editor-base';

/** A calendar date, picked with the browser's date input ("2027-06-30", as the API stores it). */
@Component({
  selector: 'app-date-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input class="input" type="date" [formField]="date()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <label class="flabel" [for]="id">{{ field().label }}<app-field-marks [marks]="marks()" /></label>
        <input class="input" type="date" [id]="id" [formField]="date()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" />
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class DateEditor extends FieldEditorBase {
  protected readonly date = computed(() => as<string>(this.control()));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.invalid() && `${this.id}-err`));
}
