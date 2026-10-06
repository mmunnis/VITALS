import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { SystemChoices } from '../../shared/system-choices.service';
import { partLabel } from '../part-labels';
import { member } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/**
 * A reference to another record (`{ recordId, linkType }`): a system chosen by name, and how it is related. The choice
 * lists active systems; a value that points at a component or an archived system keeps it, under its name.
 */
@Component({
  selector: 'app-record-link-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
      @if (ariaLabel(); as name) {
        <legend class="sr-only">{{ name }}</legend>
      } @else {
        <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
      }
      <div class="fgrid" [class.fgrid--tight]="ariaLabel()">
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-record'">{{ labels.recordId }}</label>
          <span class="select select--block select--lg">
            <select [id]="id + '-record'" [formField]="recordId()" [attr.aria-invalid]="recordErrors().length > 0 || null" [attr.aria-describedby]="recordErrors().length > 0 ? id + '-record-err' : null">
              <option value="">Choose a system</option>
              @for (choice of choices(); track choice.id) {
                <option [value]="choice.id">{{ choice.name }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <app-field-errors [for]="id + '-record-err'" [errors]="recordErrors()" />
        </div>
        <div class="field">
          <label [class]="ariaLabel() ? 'sr-only' : 'help'" [for]="id + '-type'">{{ labels.linkType }}</label>
          <span class="select select--block select--lg">
            <select [id]="id + '-type'" [formField]="linkType()" [attr.aria-invalid]="typeErrors().length > 0 || null" [attr.aria-describedby]="typeErrors().length > 0 ? id + '-type-err' : null">
              <option value="">No link type</option>
              @for (type of linkTypes(); track type.code) {
                <option [value]="type.code">{{ type.label }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <app-field-errors [for]="id + '-type-err'" [errors]="typeErrors()" />
        </div>
      </div>
      @if (systems.failed()) {
        <p class="help">The list of systems didn’t load. <button class="linkbtn" type="button" (click)="systems.reload()">Try again</button></p>
      }
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </fieldset>
  `,
})
export class RecordLinkEditor extends FieldEditorBase {
  protected readonly systems = inject(SystemChoices);
  private readonly lookups = inject(LookupsService);
  private readonly names = inject(RecordNames);

  protected readonly labels = { recordId: partLabel('recordLink', 'recordId'), linkType: partLabel('recordLink', 'linkType') };
  protected readonly recordId = computed(() => as<string>(part(this.control(), 'recordId')));
  protected readonly linkType = computed(() => as<string>(part(this.control(), 'linkType')));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly recordErrors = computed(() => messagesOf(part(this.control(), 'recordId')));
  protected readonly typeErrors = computed(() => messagesOf(part(this.control(), 'linkType')));
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  /** The name of the record the value points at, when it isn't an active system. */
  private readonly other = signal<{ readonly id: string; readonly name: string } | null>(null);

  private readonly current = computed(() => member(this.control()().value(), 'recordId'));

  protected readonly choices = computed(() => {
    const systems = this.systems.systems();
    const current = this.current();
    const other = this.other();
    return current && !systems.some((s) => s.id.toLowerCase() === current.toLowerCase())
      ? [...systems, { id: current, name: other?.id === current ? other.name : current }]
      : systems;
  });

  protected readonly linkTypes = computed(() => {
    const current = member(this.control()().value(), 'linkType');
    return this.lookups.values('LinkType').filter((type) => type.isActive || type.code === current);
  });

  constructor() {
    super();
    effect(() => {
      const current = this.current();
      if (current && this.systems.systems().length > 0 && !this.systems.systems().some((s) => s.id.toLowerCase() === current.toLowerCase())) {
        void this.names.find(current).then((found) => {
          if (found) {
            this.other.set({ id: current, name: found.kind === 'component' ? `${found.name} (component)` : found.name });
          }
        });
      }
    });
  }
}
