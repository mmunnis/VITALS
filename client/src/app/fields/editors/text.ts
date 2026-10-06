import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { settingsOf } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf } from './editor-base';

/**
 * Text on one line, or several when the field is marked multiline. Host names and IP addresses use the same editor in
 * the monospaced face they are read in. A field with a length limit counts the characters as they are typed.
 */
@Component({
  selector: 'app-text-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <input class="input" [class.mono]="mono()" [formField]="text()" [attr.aria-label]="name" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="invalid() ? id + '-err' : null" autocomplete="off" />
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <div class="field" [class.is-local]="marks()?.local">
        <label class="flabel" [for]="id">
          {{ field().label }}<app-field-marks [marks]="marks()" />
          @if (maxLength(); as max) {
            <span class="counter" [class.is-over]="length() > max" [id]="id + '-count'">{{ length() }} / {{ max }}</span>
          }
        </label>
        @if (multiline()) {
          <textarea class="textarea" [id]="id" rows="3" [formField]="text()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()"></textarea>
        } @else {
          <input class="input" [class.mono]="mono()" [id]="id" [formField]="text()" [attr.aria-invalid]="invalid() || null" [attr.aria-describedby]="describedBy()" autocomplete="off" />
        }
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </div>
    }
  `,
})
export class TextEditor extends FieldEditorBase {
  protected readonly text = computed(() => as<string>(this.control()));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly invalid = computed(() => this.errors().length > 0);
  protected readonly multiline = computed(() => this.field().type === 'text' && settingsOf(this.field())['multiline'] === true);
  protected readonly mono = computed(() => this.field().type === 'hostName' || this.field().type === 'ipAddress');
  protected readonly maxLength = computed(() => {
    const max = settingsOf(this.field())['maxLength'];
    return typeof max === 'number' && max > 0 ? max : null;
  });

  protected readonly length = computed(() => {
    const value = this.text()().value();
    return typeof value === 'string' ? value.length : 0;
  });

  protected readonly describedBy = computed(() =>
    describedBy(this.field().help && `${this.id}-help`, this.maxLength() !== null && `${this.id}-count`, this.invalid() && `${this.id}-err`),
  );
}
