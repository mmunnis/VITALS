import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { partLabel } from '../part-labels';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/**
 * An ID in another system, such as a ServiceNow CI: the ID, its name there and an address to open it. The source
 * ("ServiceNow CI") comes from the field's settings, and the server fills it in.
 */
@Component({
  selector: 'app-external-reference-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (ariaLabel(); as name) {
      <div class="fgrid fgrid--tight">
        @for (key of keys; track key) {
          <div class="field" [class.span-2]="key === 'url'">
            <input class="input" [class.mono]="key !== 'name'" [formField]="input(key)" [attr.placeholder]="key === 'url' ? 'https://' : null" [attr.aria-label]="name + ', ' + labelOf(key)" [attr.aria-invalid]="partErrors(key).length > 0 || null" [attr.aria-describedby]="partErrors(key).length > 0 ? id + '-' + key + '-err' : null" autocomplete="off" />
            <app-field-errors [for]="id + '-' + key + '-err'" [errors]="partErrors(key)" />
          </div>
        }
      </div>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
        <div class="fgrid">
          @for (key of keys; track key) {
            <div class="field" [class.span-2]="key === 'url'">
              <label class="help" [for]="id + '-' + key">{{ labelOf(key) }}</label>
              <input class="input" [class.mono]="key !== 'name'" [id]="id + '-' + key" [formField]="input(key)" [attr.placeholder]="key === 'url' ? 'https://' : null" [attr.aria-invalid]="partErrors(key).length > 0 || null" [attr.aria-describedby]="partErrors(key).length > 0 ? id + '-' + key + '-err' : null" autocomplete="off" />
              <app-field-errors [for]="id + '-' + key + '-err'" [errors]="partErrors(key)" />
            </div>
          }
        </div>
        @if (field().help) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }
  `,
})
export class ExternalReferenceEditor extends FieldEditorBase {
  protected readonly keys = ['externalId', 'name', 'url'] as const;
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly describedBy = computed(() => describedBy(this.field().help && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  protected input(key: string) {
    return as<string>(part(this.control(), key));
  }

  protected labelOf(key: string): string {
    return partLabel('externalReference', key);
  }

  protected partErrors(key: string): string[] {
    return messagesOf(part(this.control(), key));
  }

}
