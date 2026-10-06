import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { RecordLink, RecordLookupItem, RecordResponse } from '../api/types';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure, conflictOf, validationErrors } from '../shared/problems';
import { placeOf } from '../shared/record-lookup';
import { templateCode } from '../shared/template-codes';
import { RecordPicker } from '../shared/record-picker';
import { type LinkEnd, LinkEndChip } from './link-ends';
import { LinksService, MAX_LINK_NOTE } from './links.service';

/** The record a link would go to, as the dialog shows it. */
function endOf(item: RecordLookupItem): LinkEnd {
  return { kind: item.kind, name: item.name, classCode: item.classCode, templateId: item.templateId, templateName: item.templateName, systemName: item.systemName };
}

/** "Found by hrsql-p02.corp.riverton.example, a DNS alias of sqlclus01-n1 in SQLCLUS01." */
export function foundBy(item: RecordLookupItem): string | null {
  const host = item.host;
  if (!host) {
    return null;
  }

  const how =
    host.source === 'server' ? `a server in ${placeOf(item)}`
    : host.source === 'serverAlias' ? `a DNS alias of ${(host.serverHost ?? '').split('.')[0]} in ${item.name}`
    : /aliases$/i.test(host.fieldLabel) ? `a DNS alias of ${item.name}`
    : `the ${host.fieldLabel.toLowerCase()} of ${item.name}`;
  return `${how}. Links go to records, so this links to ${item.name}.`;
}

/**
 * "Add link" (spec 2 section 3, "2c"; the approved sample record-picker.html): the link type, each with what the other
 * record will say; the record it goes to, found with the record picker (the record itself left out, and records
 * already linked are tagged); how the link will read on both records; and an optional note. It is saved on its own.
 * The same link twice (same record, same type) is refused before it is sent.
 */
@Component({
  selector: 'app-add-link-dialog',
  imports: [Icon, LinkEndChip, RecordPicker],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="link-title" aria-describedby="link-lede" (close)="closed()">
      <form novalidate (submit)="save($event)">
        <div class="modal__head">
          <h2 id="link-title">Add link</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede" id="link-lede">From <strong>{{ record().name }}</strong> to another system, component or database. The link shows on both records.</p>
          @if (problem(); as problem) {
            <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <fieldset class="ltypes">
            <legend class="flabel">Link type</legend>
            @for (type of types(); track type.code) {
              <label class="ltype">
                <input type="radio" name="link-type" [value]="type.code" [checked]="type.code === linkType()" (change)="linkType.set(type.code)" />
                <span class="ltype__k">{{ type.label }}</span>
                <span class="ltype__lamp" aria-hidden="true"></span>
                <span class="ltype__inv">Other side: <b>{{ type.inverseLabel ?? type.label }}</b></span>
              </label>
            }
          </fieldset>
          <div class="field">
            <span class="flabel" id="pick-l">Links to <span class="req" aria-hidden="true">*</span><span class="sr-only">(required)</span></span>
            @if (target(); as t) {
              <div class="target" role="group" aria-labelledby="pick-l target-name">
                <span class="okey" [class.okey--sys]="t.kind === 'system'" [class.okey--comp]="t.kind === 'component'" aria-hidden="true">
                  @if (t.kind === 'system') {
                    {{ t.classCode ?? '–' }}
                  } @else {
                    {{ code(t) }}
                  }
                </span>
                <div>
                  <p class="target__name" id="target-name">{{ t.name }}</p>
                  <p class="target__sub">{{ targetSub() }}</p>
                  @if (via(); as via) {
                    <p class="target__via"><app-icon name="server" size="xs" /><span>Found by <span class="mono">{{ t.host?.name }}</span>, {{ via }}</span></p>
                  }
                </div>
                <button class="btn btn--sm" type="button" (click)="change()">Change<span class="sr-only"> the record to link to</span></button>
              </div>
            } @else {
              <app-record-picker [exclude]="record().id" [linked]="linked()" labelledBy="pick-l" [invalid]="targetError() !== null" [describedBy]="targetError() ? 'pick-err' : null" (chosen)="chose($event)" />
            }
            @if (targetError(); as error) {
              <p class="ferror" id="pick-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
            }
          </div>
          <div class="ways" [class.is-empty]="!target()" role="group" aria-labelledby="ways-k">
            <p class="ways__k label" id="ways-k">How it will read</p>
            <ul>
              <li>
                <span class="ways__on">On <b>{{ record().name }}</b></span>
                <span class="label">{{ chosenType()?.label ?? '' }}</span>
                <span class="ways__to">
                  @if (target(); as t) {
                    <app-link-end [end]="targetEnd()!" />
                  } @else {
                    The record you choose
                  }
                </span>
              </li>
              <li>
                <span class="ways__on">On <b>{{ target()?.name ?? 'that record' }}</b></span>
                <span class="label">{{ chosenType()?.inverseLabel ?? chosenType()?.label ?? '' }}</span>
                <span class="ways__to"><app-link-end [end]="thisEnd()" /></span>
              </li>
            </ul>
          </div>
          <div class="field">
            <label class="flabel" for="link-note">Note<small>Optional</small></label>
            <textarea class="textarea" id="link-note" rows="2" [maxLength]="maxNote" aria-describedby="link-note-help" placeholder="Why they’re linked, for example “Pay runs and pay history live here.”" [value]="note()" (input)="note.set($any($event.target).value)"></textarea>
            <p class="help" id="link-note-help">Shown under the link on both records.</p>
          </div>
        </div>
        <div class="modal__foot">
          <span class="help">Saved on its own. Your other changes aren’t affected.</span>
          <button class="btn" type="button" (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() || null">
            @if (saving()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Adding…</span>
            } @else {
              <app-icon name="link" /><span>Add link</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class AddLinkDialog {
  private readonly service = inject(LinksService);
  private readonly lookups = inject(LookupsService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly picker = viewChild(RecordPicker);

  /** The record whose page this is: the link's From side. */
  readonly record = input.required<RecordResponse>();

  /** For a component: its system (whose class it shows). */
  readonly system = input<RecordResponse | undefined>();

  /** The record's links now, to tag records already linked and refuse the same link twice. */
  readonly links = input.required<readonly RecordLink[]>();

  /** The link was saved. */
  readonly added = output<RecordLink>();

  protected readonly maxNote = MAX_LINK_NOTE;
  protected readonly linkType = signal('');
  protected readonly target = signal<RecordLookupItem | null>(null);
  protected readonly note = signal('');
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly targetError = signal<string | null>(null);
  private lastQuery = '';

  protected readonly types = computed(() => this.lookups.values('LinkType').filter((type) => type.isActive));
  protected readonly chosenType = computed(() => this.types().find((type) => type.code === this.linkType()));

  /** Records already linked to this one, by id, tagged "Linked · Depends on". */
  protected readonly linked = computed(() => new Map(this.links().map((link) => [link.otherRecordId.toLowerCase(), `Linked · ${link.label}`])));

  protected readonly thisEnd = computed<LinkEnd>(() => {
    const r = this.record();
    return { kind: r.kind, name: r.name, classCode: r.kind === 'system' ? r.classCode : (this.system()?.classCode ?? null), templateId: r.templateId, templateName: r.templateName, systemName: r.systemName };
  });

  protected readonly targetEnd = computed(() => (this.target() ? endOf(this.target()!) : null));

  protected readonly targetSub = computed(() => {
    const t = this.target();
    if (!t) {
      return '';
    }

    const what = t.kind === 'component' ? `${t.templateName || 'Component'} in ${t.systemName ?? 'its system'}` : `${t.typeCode?.toLowerCase() === 'infrastructure' ? 'Infrastructure system' : 'System'}, class ${t.classCode ?? 'not set'}`;
    return t.shortDescription ? `${what} · ${t.shortDescription}` : what;
  });

  protected readonly via = computed(() => (this.target() ? foundBy(this.target()!) : null));

  protected code(item: RecordLookupItem): string {
    return templateCode(item.templateId, item.templateName);
  }

  /** Opens the dialog, empty, on the first link type. */
  open(): void {
    this.linkType.set(this.types()[0]?.code ?? '');
    this.target.set(null);
    this.note.set('');
    this.problem.set(null);
    this.targetError.set(null);
    this.lastQuery = '';
    this.dialog().nativeElement.showModal();
    this.picker()?.focus('');
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.saving.set(false);
  }

  protected chose(item: RecordLookupItem): void {
    this.target.set(item);
    this.targetError.set(null);
    this.lastQuery = item.host?.name ?? item.name;
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>('.target .btn')?.focus(), { injector: this.injector });
  }

  /** Back to the picker, with what found the record. */
  protected change(): void {
    this.target.set(null);
    afterNextRender(() => this.picker()?.focus(this.lastQuery), { injector: this.injector });
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    this.problem.set(null);
    const target = this.target();
    const type = this.chosenType();
    if (!target) {
      this.targetError.set('Choose the record to link to.');
      this.picker()?.focus();
      return;
    }

    if (!type) {
      this.problem.set('Choose a link type.');
      return;
    }

    if (this.links().some((link) => link.direction === 'outgoing' && link.otherRecordId.toLowerCase() === target.recordId.toLowerCase() && link.linkTypeCode.toLowerCase() === type.code.toLowerCase())) {
      this.targetError.set(`${this.record().name} is already linked to ${target.name} as “${type.label}”. Choose another record or another link type.`);
      return;
    }

    this.saving.set(true);
    try {
      const link = await this.service.add(this.record().id, target.recordId, type.code, this.note());
      this.close();
      this.added.emit(link);
    } catch (error) {
      const problems = validationErrors(error);
      const conflict = conflictOf(error);
      if (problems) {
        this.targetError.set(problems['toRecordId']?.join(' ') ?? null);
        const rest = Object.entries(problems).filter(([key]) => key !== 'toRecordId').flatMap(([, messages]) => messages);
        this.problem.set(rest.length > 0 ? rest.join(' ') : null);
      } else if (conflict) {
        this.problem.set(conflict.title);
      } else {
        this.problem.set(actionFailure(error, 'add links'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
