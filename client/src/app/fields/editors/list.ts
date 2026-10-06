import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Icon } from '../../shared/icon';
import { FieldEditor } from '../field-editor';
import { type EditField, FIELD_TYPE_REGISTRY, entryOf, isKnownType } from '../field-type';
import { itemShape } from '../types/list';
import { FieldErrorsView, FieldMarksView, describedBy } from './editor-base';
import { HostList } from './host-list';
import { ItemActions, ItemsEditorBase, addItem } from './items';
import { UnknownEditor } from './unknown';

/** What "Add …" adds, by item type. */
const NOUNS: Readonly<Record<string, string>> = {
  text: 'line',
  richText: 'entry',
  number: 'number',
  date: 'date',
  url: 'link',
  ipAddress: 'IP address',
  hostName: 'host name',
  externalReference: 'reference',
  recordLink: 'link to a system',
  attachment: 'files',
};

/**
 * A list of one type of value. Items whose type brings its own table or cards (servers, contacts, certificates and
 * secrets) are edited by that type's editor, all together, as the reading page shows them; host names are chips in one
 * box (the database server sample's DNS aliases); any other item is a row with its own editor, moved with the arrows. A
 * list whose item type this version can't edit is kept as it is.
 */
@Component({
  selector: 'app-list-editor',
  imports: [FieldEditor, FieldErrorsView, FieldMarksView, HostList, Icon, ItemActions, UnknownEditor],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!editable()) {
      <app-unknown-editor [field]="field()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />
    } @else if (block()) {
      <app-field-editor [field]="itemField()" [control]="control()" [marks]="marks()" [ariaLabel]="ariaLabel()" />
    } @else if (item().type === 'hostName') {
      <div class="field" [class.is-local]="marks()?.local">
        @if (ariaLabel()) {
          <app-host-list [control]="control()" [label]="ariaLabel()!" [id]="id" />
        } @else {
          <label class="flabel" [for]="id">{{ field().label }}<app-field-marks [marks]="marks()" /></label>
          <app-host-list [control]="control()" [label]="field().label" [id]="id" [describedByExtra]="field().help ? id + '-help' : null" />
          @if (field().help) {
            <p class="help" [id]="id + '-help'">{{ field().help }}</p>
          }
        }
      </div>
    } @else {
      <fieldset class="field" [class.is-local]="marks()?.local" [attr.aria-describedby]="describedBy()">
        @if (ariaLabel(); as name) {
          <legend class="sr-only">{{ name }}</legend>
        } @else {
          <legend class="flabel">{{ field().label }}<app-field-marks [marks]="marks()" /></legend>
        }
        @if (nodes().length === 0) {
          <div class="emptybox">
            <span>Nothing in this list yet.</span>
            <button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add {{ noun() }}</button>
          </div>
        } @else {
          <ol class="lrows">
            @for (row of rows(); track row.key; let i = $index) {
              @let node = row.node;
              <li class="lrow" [id]="id + '-' + i">
                <app-field-editor [field]="itemField()" [control]="node" [ariaLabel]="field().label + ', item ' + (i + 1)" />
                <app-item-actions [index]="i" [count]="nodes().length" [what]="'item ' + (i + 1)" (moved)="move(i, $event)" (removed)="remove(i)" />
              </li>
            }
          </ol>
          <div><button class="btn btn--sm" type="button" data-add (click)="add()"><app-icon name="plus" size="xs" />Add {{ noun() }}</button></div>
        }
        @if (field().help && !ariaLabel()) {
          <p class="help" [id]="id + '-help'">{{ field().help }}</p>
        }
        <app-field-errors [for]="id + '-err'" [errors]="errors()" />
      </fieldset>
    }
  `,
})
export class ListEditor extends ItemsEditorBase {
  private readonly registry = inject(FIELD_TYPE_REGISTRY);

  protected readonly item = computed(() => itemShape(this.field()));
  protected readonly itemType = 'list';
  protected readonly firstPart = '';

  /** The items' field: the list's own key, label and help, with the item type and its settings. */
  protected readonly itemField = computed<EditField>(() => ({ ...this.field(), type: this.item().type, settings: this.item().settings }));

  protected readonly editable = computed(() => isKnownType(this.registry, this.item().type) && this.item().type !== 'list' && this.item().type !== 'table');
  protected readonly block = computed(() => entryOf(this.registry, this.item().type).layout(this.item(), this.registry) === 'block');
  protected readonly noun = computed(() => NOUNS[this.item().type] ?? 'item');
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  /** Adds an empty item of the list's type and puts focus in it. */
  protected override add(): void {
    addItem(this.control(), entryOf(this.registry, this.item().type).toDraft(null, this.item(), this.registry));
    this.focusLater(`#${this.id}-${this.nodes().length - 1} :is(input, select, textarea, [contenteditable])`);
  }
}
