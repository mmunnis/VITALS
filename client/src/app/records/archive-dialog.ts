import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { ComponentNode, RecordResponse } from '../api/types';
import { CLOCK, daysFrom, formatMoment, formatShortDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure } from '../shared/problems';
import { TemplatesService } from '../shared/templates.service';
import { countWord } from './template-update-page';
import { RecordsService } from './records.service';
import { WATCH_DAYS } from './record-plate';

/** One line of the manifest: the record, then each component under it. */
interface ManifestRow {
  readonly id: string;
  readonly name: string;
  readonly child: boolean;
  readonly detail: string | null;
  readonly kind: string;
}

/**
 * Archive and restore (spec 2, section 3; the approved archive-and-restore sample). The confirmation names exactly what
 * goes together, as one batch (the record and the components under it, with what each holds), what is kept and what
 * changes, and the certificates and secrets that will get no reminders. Restore brings back the same batch. Cancel has
 * the focus; the API's refusal (a name taken meanwhile, a system still archived) stays in the dialog.
 */
@Component({
  selector: 'app-archive-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <dialog class="modal" [class.modal--sm]="mode() === 'restore'" #dialog aria-labelledby="ar-title" aria-describedby="ar-lede" (close)="problem.set(null)">
      <form novalidate (submit)="go($event)">
        <div class="modal__head">
          <h2 id="ar-title">{{ mode() === 'archive' ? 'Archive' : 'Restore' }} {{ r.name }}?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          <p class="modal__lede" id="ar-lede">{{ lede() }}</p>
          @if (problem(); as problem) {
            <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
          }
          <div class="manifest">
            <div class="manifest__strip" aria-hidden="true">
              <span>{{ mode() === 'archive' ? 'Archived together' : 'Archived together on ' + archivedOn() }}</span>
              <span>{{ rows().length === 1 ? '1 record' : rows().length + ' records' }}</span>
            </div>
            <ol [attr.aria-label]="mode() === 'archive' ? 'What will be archived' : 'What will be restored'">
              @for (row of rows(); track row.id) {
                <li [class.mf--child]="row.child">
                  <span class="mf__spine" [class.mf__spine--child]="row.child" [class.hatch]="mode() === 'restore'" aria-hidden="true">{{ row.child ? '' : classCode() }}</span>
                  <span class="mf__name">
                    <strong>{{ row.name }}</strong>
                    @if (mode() === 'archive' && row.detail) {
                      <span>{{ row.detail }}</span>
                    }
                  </span>
                  <span class="mf__kind"><span class="kind">{{ row.kind }}</span></span>
                </li>
              }
            </ol>
          </div>
          @if (mode() === 'archive') {
            <dl class="keepchange">
              <div>
                <dt class="label"><app-icon name="check" size="xs" />Kept as they are</dt>
                <dd>
                  <ul>
                    <li>Every field and value, including stored secret values</li>
                    <li>Links, in both directions</li>
                    <li>Knowledge entries and attachments</li>
                    <li>History, with this archive in it</li>
                  </ul>
                </dd>
              </div>
              <div>
                <dt class="label"><app-icon name="archive" size="xs" />What changes</dt>
                <dd>
                  <ul>
                    <li>{{ rows().length === 1 ? 'It leaves' : 'They leave' }} the Systems list unless “Show archived” is on</li>
                    <li>Nothing on {{ rows().length === 1 ? 'it' : 'them' }} can be edited until {{ rows().length === 1 ? 'it is' : 'they are' }} restored</li>
                    <li>{{ rows().length === 1 ? 'Its' : 'Their' }} certificates and secrets stop counting toward expiry reminders</li>
                  </ul>
                </dd>
              </div>
            </dl>
            @if (soon().length > 0) {
              <div class="callout callout--warn">
                <app-icon name="alert" size="md" />
                <div>
                  <strong>{{ countWord(soon().length) }} {{ soon().length === 1 ? 'item expires' : 'items expire' }} within {{ watchDays }} days and will get no reminders</strong>
                  @for (item of soon(); track $index) {
                    The {{ item.kind }} <span class="mono">{{ item.name }}</span>{{ item.where ? ' on ' + item.where : '' }} {{ item.past ? 'expired' : 'expires' }} {{ item.date }}.
                  }
                </div>
              </div>
            }
          } @else {
            <p>
              {{ rows().length === 1 ? 'It returns' : 'They return' }} to the Systems list, can be edited again, and {{ rows().length === 1 ? 'its' : 'their' }} certificates and
              secrets count toward expiry reminders again.
            </p>
          }
        </div>
        <div class="modal__foot">
          @if (mode() === 'archive') {
            <span class="help">Recorded in {{ r.name }}’s history with your name.</span>
          }
          <button class="btn" type="button" #cancel (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() || null">
            @if (busy()) {
              <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>{{ mode() === 'archive' ? 'Archiving…' : 'Restoring…' }}</span>
            } @else {
              <app-icon [name]="mode() === 'archive' ? 'archive' : 'retry'" /><span>{{ mode() === 'archive' ? 'Archive' : 'Restore' }} {{ r.name }}</span>
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class ArchiveDialog {
  private readonly records = inject(RecordsService);
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);
  private readonly now = inject(CLOCK);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly cancel = viewChild.required<ElementRef<HTMLButtonElement>>('cancel');

  readonly record = input.required<RecordResponse>();

  /** A component's system: its class letter heads the manifest. */
  readonly system = input<RecordResponse | undefined>();

  /** The record after the API archived or restored it. */
  readonly done = output<RecordResponse>();

  protected readonly mode = signal<'archive' | 'restore'>('archive');
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly countWord = countWord;
  protected readonly watchDays = WATCH_DAYS;

  protected readonly classCode = computed(() => this.record().classCode ?? this.system()?.classCode ?? '');
  protected readonly archivedOn = computed(() => formatMoment(this.record().updatedAt));

  protected readonly rows = computed<ManifestRow[]>(() => {
    const r = this.record();
    const holds = (id: string) => {
      const names = r.expiring.filter((item) => item.recordId === id && item.kind !== 'date').map((item) => item.name);
      return names.length > 0 ? `holds ${names.join(', ')}` : null;
    };
    const type = (code: string | null) => (code ? this.lookups.label('SystemType', code) : null);
    const own = r.kind === 'system' ? r.knowledgeEntryCountWithComponents : r.knowledgeEntryCount;
    const entries = own === 0 ? null : `${own === 1 ? '1 knowledge entry' : `${own} knowledge entries`}${r.components.length > 0 && r.knowledgeEntryCountWithComponents > r.knowledgeEntryCount ? ', including its components’' : ''}`;
    const rows: ManifestRow[] = [{ id: r.id, name: r.name, child: false, detail: [type(r.typeCode), entries].filter((p) => p).join(' · ') || null, kind: r.kind === 'system' ? 'System' : r.templateName }];
    const visit = (nodes: readonly ComponentNode[]) => {
      for (const node of nodes) {
        rows.push({ id: node.id, name: node.name, child: true, detail: [type(node.typeCode), holds(node.id)].filter((p) => p).join(' · ') || null, kind: this.templates.find(node.templateId)?.name ?? 'Component' });
        visit(node.children);
      }
    };
    visit(r.components);
    return rows;
  });

  protected readonly lede = computed(() => {
    const name = this.record().name;
    const others = this.rows().length - 1;
    const parts = this.record().kind === 'system' ? 'components' : 'sub-components';
    if (this.mode() === 'restore') {
      return others === 0 ? `Restores ${name}.` : `Restores ${name} and the ${others === 1 ? '1 ' + parts.slice(0, -1) : others + ' ' + parts} archived with it.`;
    }

    return others === 0
      ? `${name} is archived. It stays readable, and restoring ${name} brings it back.`
      : `${name} and its ${others === 1 ? '1 ' + parts.slice(0, -1) : others + ' ' + parts} are archived together, as one batch. They stay readable, and restoring ${name} brings ${others === 1 ? 'both' : `all ${countWord(others + 1).toLowerCase()}`} back.`;
  });

  /** Certificates and secrets that expire within 30 days (or have expired): archiving stops their reminders. */
  protected readonly soon = computed(() => {
    const r = this.record();
    return r.expiring
      .filter((item) => item.kind !== 'date' && daysFrom(this.now(), item.expiresOn) <= WATCH_DAYS)
      .map((item) => ({
        kind: item.kind === 'certificate' ? 'certificate' : 'secret',
        name: item.name,
        where: item.recordId === r.id ? null : item.recordName,
        past: daysFrom(this.now(), item.expiresOn) < 0,
        date: formatShortDay(item.expiresOn),
      }));
  });

  /** Opens the confirmation to archive (or, for an archived record, to restore); Cancel has the focus. */
  open(mode: 'archive' | 'restore'): void {
    this.mode.set(mode);
    this.problem.set(null);
    this.dialog().nativeElement.showModal();
    afterNextRender(() => this.cancel().nativeElement.focus(), { injector: this.injector });
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected async go(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    const r = this.record();
    this.busy.set(true);
    this.problem.set(null);
    try {
      const result = this.mode() === 'archive' ? await this.records.archive(r.kind, r.id) : await this.records.restore(r.id);
      this.close();
      this.done.emit(result);
    } catch (error) {
      this.problem.set(actionFailure(error, this.mode() === 'archive' ? 'archive records' : 'restore records'));
    } finally {
      this.busy.set(false);
    }
  }
}
