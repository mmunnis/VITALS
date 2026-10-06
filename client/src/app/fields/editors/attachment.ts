import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { EditContext } from '../edit-context';
import { fileSize } from '../types/attachment';
import { asArray, asRecord } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, describedBy, item, messagesOf, part } from './editor-base';

/**
 * Which of the record's files the field shows (`{ attachmentIds }`). Files are uploaded to the record itself; this
 * chooses among them. An id the record no longer has a file for is kept, and said so, until it is cleared.
 */
@Component({
  selector: 'app-attachment-editor',
  imports: [FieldErrorsView, FieldMarksView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
      @if (ariaLabel(); as name) {
        <legend class="sr-only">{{ name }}</legend>
      } @else {
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
      }
      @if (choices().length === 0) {
        <div class="emptybox"><span>This record has no files yet.</span></div>
      } @else {
        <ul class="choices">
          @for (choice of choices(); track choice.id; let i = $index) {
            <li>
              <label class="check">
                <input type="checkbox" [checked]="choice.chosen" (change)="toggle(choice.id, $event)" [attr.aria-invalid]="choice.errors.length > 0 || null" [attr.aria-describedby]="choice.errors.length > 0 ? id + '-' + i + '-err' : null" />
                <span>
                  {{ choice.name }}
                  @if (choice.size) {
                    <small>{{ choice.size }}</small>
                  }
                </span>
              </label>
              <app-field-errors [for]="id + '-' + i + '-err'" [errors]="choice.errors" />
            </li>
          }
        </ul>
      }
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </fieldset>
  `,
})
export class AttachmentEditor extends FieldEditorBase {
  private readonly context = inject(EditContext);

  private readonly ids = computed(() => asArray(asRecord(this.control()().value())?.['attachmentIds']).filter((id): id is string => typeof id === 'string'));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  /** The record's files, ticked when the field shows them, then any id the record has no file for. */
  protected readonly choices = computed(() => {
    const chosen = this.ids();
    const list = part(this.control(), 'attachmentIds');
    const errorsAt = (id: string) => {
      const index = chosen.findIndex((c) => c.toLowerCase() === id.toLowerCase());
      return index < 0 || !list ? [] : messagesOf(item(list, index));
    };
    const files = this.context.attachments().map((file) => ({
      id: file.id,
      name: file.fileName,
      size: fileSize(file.sizeBytes),
      chosen: chosen.some((id) => id.toLowerCase() === file.id.toLowerCase()),
      errors: errorsAt(file.id),
    }));
    const missing = chosen
      .filter((id) => !files.some((file) => file.id.toLowerCase() === id.toLowerCase()))
      .map((id) => ({ id, name: `A file this record no longer has (${id})`, size: null, chosen: true, errors: errorsAt(id) }));
    return [...files, ...missing];
  });

  protected toggle(id: string, event: Event): void {
    const checked = (event.target as HTMLInputElement).checked;
    const others = this.ids().filter((chosen) => chosen.toLowerCase() !== id.toLowerCase());
    this.control()().value.update((value) => ({ ...asRecord(value), attachmentIds: checked ? [...others, id] : others }));
  }
}
