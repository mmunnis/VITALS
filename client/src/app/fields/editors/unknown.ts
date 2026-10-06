import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, messagesOf } from './editor-base';

/**
 * A value this page can't edit: a type this version of VITALS doesn't know (after a downgrade, say), or a list or table
 * whose items it doesn't know. It is shown as it is stored, read-only, and saved back untouched (spec 1, 4.4).
 */
@Component({
  selector: 'app-unknown-editor',
  imports: [FieldErrorsView, FieldMarksView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local">
      @if (ariaLabel(); as name) {
        <span class="sr-only">{{ name }}</span>
      } @else {
        <span class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></span>
      }
      <pre class="raw">{{ json() }}</pre>
      <p class="help">This version of VITALS can’t edit a “{{ field().type }}” value, so it is kept as it is stored.</p>
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class UnknownEditor extends FieldEditorBase {
  protected readonly json = computed(() => JSON.stringify(this.control()().value(), null, 2) ?? 'null');
  protected readonly errors = computed(() => messagesOf(this.control()));
}
