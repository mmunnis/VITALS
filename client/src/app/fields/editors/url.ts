import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { partLabel } from '../part-labels';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/** A link: the text people see and the address it opens (http or https; the server checks it). */
@Component({
  selector: 'app-url-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <div class="fgrid fgrid--tight">
        <div class="field">
          <input class="input" [formField]="labelText()" [attr.aria-label]="name + ', ' + labels.label" [attr.aria-invalid]="labelErrors().length > 0 || null" [attr.aria-describedby]="labelErrors().length > 0 ? id + '-label-err' : null" autocomplete="off" />
          <app-field-errors [for]="id + '-label-err'" [errors]="labelErrors()" />
        </div>
        <div class="field">
          <input class="input mono" [formField]="address()" placeholder="https://" [attr.aria-label]="name + ', ' + labels.url" [attr.aria-invalid]="urlErrors().length > 0 || null" [attr.aria-describedby]="urlErrors().length > 0 ? id + '-url-err' : null" autocomplete="off" />
          <app-field-errors [for]="id + '-url-err'" [errors]="urlErrors()" />
        </div>
      </div>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
        <div class="fgrid">
          <div class="field">
            <label class="help" [for]="id + '-label'">{{ labels.label }}</label>
            <input class="input" [id]="id + '-label'" [formField]="labelText()" [attr.aria-invalid]="labelErrors().length > 0 || null" [attr.aria-describedby]="labelErrors().length > 0 ? id + '-label-err' : null" autocomplete="off" />
            <app-field-errors [for]="id + '-label-err'" [errors]="labelErrors()" />
          </div>
          <div class="field">
            <label class="help" [for]="id + '-url'">{{ labels.url }}</label>
            <input class="input mono" [id]="id + '-url'" [formField]="address()" placeholder="https://" [attr.aria-invalid]="urlErrors().length > 0 || null" [attr.aria-describedby]="urlErrors().length > 0 ? id + '-url-err' : null" autocomplete="off" />
            <app-field-errors [for]="id + '-url-err'" [errors]="urlErrors()" />
          </div>
        </div>
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }
  `,
})
export class UrlEditor extends FieldEditorBase {
  protected readonly labels = { label: partLabel('url', 'label'), url: partLabel('url', 'url') };
  protected readonly labelText = computed(() => as<string>(part(this.control(), 'label')));
  protected readonly address = computed(() => as<string>(part(this.control(), 'url')));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly labelErrors = computed(() => messagesOf(part(this.control(), 'label')));
  protected readonly urlErrors = computed(() => messagesOf(part(this.control(), 'url')));
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));
}
