import { ChangeDetectionStrategy, Component, Injector, afterNextRender, computed, effect, inject, signal, viewChild } from '@angular/core';
import { FormField } from '@angular/forms/signals';
import type { RecordLookupItem } from '../../api/types';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { RecordNames } from '../../shared/record-names.service';
import { RecordPicker } from '../../shared/record-picker';
import { templateCode } from '../../shared/template-codes';
import { EditContext } from '../edit-context';
import { member, settingsOf } from '../values';
import { FieldEditorBase, FieldErrorsView, FieldMarksView, as, describedBy, messagesOf, part } from './editor-base';

/** The record a link field points at, as the field shows it. */
interface Target {
  readonly id: string;
  readonly name: string;
  readonly kind: 'system' | 'component';
  readonly key: string;
  readonly sub: string;
}

/**
 * A reference to another record (`{ recordId, linkType }`, a "Link to a system" field): how it is related, and the record
 * it points at, found with the record picker (spec 2 section 3, "2c": systems, components and databases by name or
 * alias, records by host name). The link types offered are the ones the template's field allows (6b). A field links one way: only this record shows it. The chosen record shows as a card
 * with "Change"; one that no longer exists says so.
 */
@Component({
  selector: 'app-record-link-editor',
  imports: [FieldErrorsView, FieldMarksView, FormField, Icon, RecordPicker],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="field" [class.is-local]="marks()?.local" role="group" [attr.aria-labelledby]="id + '-l'" [attr.aria-describedby]="describedBy()">
      <span class="flabel" [id]="id + '-l'">{{ ariaLabel() ?? field().label }}<app-field-marks [marks]="marks()" /></span>
      <div class="linkfield">
        <div class="linkfield__row">
          <span class="select">
            <select [id]="id + '-type'" [formField]="linkType()" [attr.aria-label]="'Link type for ' + (ariaLabel() ?? field().label)" [attr.aria-invalid]="typeErrors().length > 0 || null" [attr.aria-describedby]="typeErrors().length > 0 ? id + '-type-err' : null">
              <option value="">No link type</option>
              @for (type of linkTypes(); track type.code) {
                <option [value]="type.code">{{ type.label }}</option>
              }
            </select>
            <app-icon name="down" size="xs" />
          </span>
          <div>
            @if (target(); as t) {
              <div class="target" role="group" [attr.aria-labelledby]="id + '-l ' + id + '-name'">
                <span class="okey" [class.okey--sys]="t.kind === 'system'" [class.okey--comp]="t.kind === 'component'" aria-hidden="true">{{ t.key }}</span>
                <div>
                  <p class="target__name" [id]="id + '-name'">{{ t.name }}</p>
                  <p class="target__sub">{{ t.sub }}</p>
                </div>
                <button class="btn btn--sm" type="button" (click)="change()">Change<span class="sr-only"> the record {{ ariaLabel() ?? field().label }} links to</span></button>
              </div>
            } @else if (missing(); as id) {
              <div class="target">
                <span class="okey okey--comp" aria-hidden="true">?</span>
                <div><p class="target__name">A record that no longer exists</p><p class="target__sub mono">{{ id }}</p></div>
                <button class="btn btn--sm" type="button" (click)="change()">Change</button>
              </div>
            } @else {
              <app-record-picker
                [pop]="true"
                placeholder="Find a system, component, database or host name"
                [inputId]="id + '-q'"
                [labelledBy]="id + '-l'"
                [exclude]="context?.recordId() ?? null"
                [invalid]="recordErrors().length > 0"
                [describedBy]="recordErrors().length > 0 ? id + '-record-err' : null"
                (chosen)="pick($event)"
              />
            }
            <app-field-errors [for]="id + '-record-err'" [errors]="recordErrors()" />
          </div>
        </div>
        <app-field-errors [for]="id + '-type-err'" [errors]="typeErrors()" />
      </div>
      @if (field().help && !ariaLabel()) {
        <p class="help" [id]="id + '-help'">{{ field().help }}</p>
      }
      <app-field-errors [for]="id + '-err'" [errors]="errors()" />
    </div>
  `,
})
export class RecordLinkEditor extends FieldEditorBase {
  private readonly lookups = inject(LookupsService);
  private readonly names = inject(RecordNames);
  private readonly injector = inject(Injector);
  protected readonly context = inject(EditContext, { optional: true });
  private readonly picker = viewChild(RecordPicker);

  protected readonly recordId = computed(() => as<string>(part(this.control(), 'recordId')));
  protected readonly linkType = computed(() => as<string>(part(this.control(), 'linkType')));
  protected readonly errors = computed(() => messagesOf(this.control()));
  protected readonly recordErrors = computed(() => messagesOf(part(this.control(), 'recordId')));
  protected readonly typeErrors = computed(() => messagesOf(part(this.control(), 'linkType')));
  protected readonly describedBy = computed(() => describedBy(this.field().help && !this.ariaLabel() && `${this.id}-help`, this.errors().length > 0 && `${this.id}-err`));

  private readonly current = computed(() => member(this.control()().value(), 'recordId'));

  /** What is known of the record the value points at: from the picker, or read by its id. */
  private readonly known = signal<Target | null>(null);

  /** An id that points at no record. */
  protected readonly missing = signal<string | null>(null);

  protected readonly target = computed(() => {
    const known = this.known();
    return known && known.id.toLowerCase() === this.current()?.toLowerCase() ? known : null;
  });

  /**
   * The link types on offer: the active ones the field allows (its `linkTypes` setting; all when it has none), and the
   * value's own, whatever it is, so the select shows it.
   */
  protected readonly linkTypes = computed(() => {
    const current = member(this.control()().value(), 'linkType');
    const allowed = settingsOf(this.field())['linkTypes'];
    const allows = (code: string) => !Array.isArray(allowed) || allowed.some((a) => typeof a === 'string' && a.toLowerCase() === code.toLowerCase());
    return this.lookups.values('LinkType').filter((type) => (type.isActive && allows(type.code)) || type.code === current);
  });

  constructor() {
    super();
    // A value the field already had: read the record it points at, to show it.
    effect(() => {
      const current = this.current();
      if (!current || this.known()?.id.toLowerCase() === current.toLowerCase()) {
        this.missing.set(null);
        return;
      }

      void this.names.find(current).then(
        (found) => {
          if (this.current() !== current) {
            return;
          }

          if (found) {
            this.known.set({
              id: found.id,
              name: found.name,
              kind: found.kind,
              key: found.kind === 'system' ? (found.classCode ?? '–') : templateCode(found.templateId ?? '', found.templateName ?? ''),
              sub: found.kind === 'component' ? `${found.templateName ?? 'Component'} in ${found.systemName ?? 'its system'}` : `System${found.classCode ? `, class ${found.classCode}` : ''}`,
            });
          } else {
            this.missing.set(current);
          }
        },
        () => this.missing.set(null),
      );
    });
  }

  protected pick(item: RecordLookupItem): void {
    this.known.set({
      id: item.recordId,
      name: item.name,
      kind: item.kind,
      key: item.kind === 'system' ? (item.classCode ?? '–') : templateCode(item.templateId, item.templateName),
      sub: item.kind === 'component' ? `${item.templateName || 'Component'} in ${item.systemName ?? 'its system'}` : `System, class ${item.classCode ?? 'not set'}`,
    });
    this.missing.set(null);
    this.recordId()().value.set(item.recordId);
    afterNextRender(() => document.getElementById(`${this.id}-name`)?.closest('.target')?.querySelector<HTMLElement>('.btn')?.focus(), { injector: this.injector });
  }

  /** Back to the picker: the field lets go of its record until another is chosen. */
  protected change(): void {
    const name = this.target()?.name ?? '';
    this.known.set(null);
    this.missing.set(null);
    this.recordId()().value.set('');
    afterNextRender(() => this.picker()?.focus(name), { injector: this.injector });
  }
}
