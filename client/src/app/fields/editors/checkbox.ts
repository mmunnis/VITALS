import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, messagesOf } from './editor-base';

/**
 * Yes or no. Until someone ticks or clears it the value stays unset (null), as stored, so opening and saving a record
 * never turns "not answered" into "no".
 */
@Component({
  selector: 'app-checkbox-editor',
  imports: [FieldErrorsView, FieldMarksView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input type="checkbox" class="checkbox" [checked]="checked()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" (change)="toggle($event)" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <span class="flabel" [id]="id + '-label'">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
        <label class="check radios">
          <input type="checkbox" [id]="id" [checked]="checked()" [attr.aria-labelledby]="id + '-label'" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" (change)="toggle($event)" />
          <span aria-hidden="true">Yes</span>
        </label>
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class CheckboxEditor extends FieldEditorBase {
  protected readonly checked = computed(() => this.control()().value() === true);
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.invalid() && `${this.id}-err`));

  protected toggle(event: Event): void {
    this.control()().value.set((event.target as HTMLInputElement).checked);
  }
}
