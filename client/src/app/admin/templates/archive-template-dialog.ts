import { ChangeDetectionStrategy, Component, type ElementRef, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { TemplateRecords, TemplateRegisterItem } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { actionFailure, loadFailure } from '../../shared/problems';
import { templateCode } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { TemplatesApi } from './templates-api';
import { archivedWords, records, unitOf } from './template-words';

/** How many of the records made with a template the archive dialog lists. */
export const ARCHIVE_LISTED = 50;

/**
 * Archive and Restore (the admin screens spec 4.2 and the templates sample): what changes and what doesn't. Archiving
 * lists the records made with the template, which keep working on their versions; the template is no longer offered and
 * can't be changed until it is restored. Restoring offers it again, by its name, unless an active template has taken it.
 */
@Component({
  selector: 'app-archive-template-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" [class.modal--sm]="restoring()" #dialog aria-labelledby="ar-title" aria-describedby="ar-lede" (cancel)="cancel($event)" (close)="closed.emit()">
      <form novalidate (submit)="go($event)">
        <div class="modal__head">
          <h2 id="ar-title">{{ restoring() ? 'Restore' : 'Archive' }} {{ template().name }}?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (problem(); as problem) {
            <div class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></div>
          }
          @if (restoring()) {
            <p class="modal__lede" id="ar-lede">It’s offered again when someone adds {{ template().appliesTo === 'system' ? 'a system' : 'a component' }}, as version {{ template().currentVersion }}, and it can be edited again.</p>
            <div class="manifest">
              <div class="manifest__strip" aria-hidden="true"><span>{{ archived() }}</span><span>{{ total() === 0 ? 'No records' : count() }}</span></div>
              <ol aria-label="Template to restore">
                <li>
                  <span class="mf__spine hatch" aria-hidden="true">{{ code() }}</span>
                  <span class="mf__name"><strong>{{ template().name }}</strong><span>{{ template().description || 'No description' }}</span></span>
                  <span class="mf__kind"><span class="kind">{{ template().appliesTo === 'system' ? 'Systems' : 'Components' }}</span></span>
                </li>
              </ol>
            </div>
          } @else {
            <p class="modal__lede" id="ar-lede">
              {{ template().name }} won’t be offered when someone adds {{ template().appliesTo === 'system' ? 'a system' : 'a component' }}.
              @if (total() === 0) {
                No {{ unit()[0] }} uses it.
              } @else {
                The {{ count() }} made with it {{ total() === 1 ? 'keeps' : 'keep' }} working{{ versions() }}.
              }
            </p>
            @if (list(); as list) {
              @if (list.items.length > 0) {
                <div class="manifest">
                  <div class="manifest__strip" aria-hidden="true"><span>{{ unit()[1] }} made with {{ template().name }}</span><span>{{ list.allRecords }} {{ list.allRecords === 1 ? 'record' : 'records' }} · {{ stripVersions() }}</span></div>
                  <ol [attr.aria-label]="unitTitle() + ' made with ' + template().name">
                    @for (r of list.items; track r.id) {
                      <li>
                        <span class="mf__spine" aria-hidden="true">{{ r.kind === 'system' ? (r.classCode ?? '–') : code() }}</span>
                        <span class="mf__name"><strong>{{ r.name }}</strong><span>{{ r.system ? 'Part of ' + r.system.name : r.ownerName ? 'Class ' + (r.classCode ?? '–') + ' · ' + r.ownerName : 'Class ' + (r.classCode ?? '–') }}</span></span>
                        <span class="mf__kind"><span class="stag stag--quiet"><span>v{{ r.templateVersion }}</span></span></span>
                      </li>
                    }
                  </ol>
                </div>
                @if (list.total > list.items.length) {
                  <p class="help">And {{ list.total - list.items.length }} more.</p>
                }
              }
            } @else if (loading()) {
              <p class="muted" role="status">Finding the records made with it…</p>
            }
            <dl class="keepchange">
              <div>
                <dt class="label"><app-icon name="check" size="xs" />Kept as they are</dt>
                <dd>
                  <ul>
                    @if (total() > 0) {
                      <li>{{ which() }}, with every value, link and knowledge entry</li>
                      <li>Their edit pages, exports and search results</li>
                    }
                    <li>Every version of {{ template().name }}, and its history</li>
                  </ul>
                </dd>
              </div>
              <div>
                <dt class="label"><app-icon name="archive" size="xs" />What changes</dt>
                <dd>
                  <ul>
                    <li>“Add {{ unit()[0] }}” no longer offers it</li>
                    <li>It leaves this list unless “Show archived” is on</li>
                    <li>It can’t be edited until it’s restored</li>
                  </ul>
                </dd>
              </div>
            </dl>
          }
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" data-cancel (click)="close()">Cancel</button>
          <button class="btn btn--primary" type="submit" [attr.aria-disabled]="busy() ? 'true' : null">
            <app-icon [name]="restoring() ? 'retry' : 'archive'" />{{ busy() ? (restoring() ? 'Restoring…' : 'Archiving…') : (restoring() ? 'Restore ' : 'Archive ') + template().name }}
          </button>
        </div>
      </form>
    </dialog>
  `,
})
export class ArchiveTemplateDialog {
  private readonly api = inject(TemplatesApi);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly template = input.required<TemplateRegisterItem>();

  /** Done: true when the template was archived, false when restored. */
  readonly done = output<boolean>();
  readonly closed = output();

  protected readonly list = signal<TemplateRecords | null>(null);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly restoring = computed(() => this.template().isArchived);
  protected readonly code = computed(() => templateCode(this.template().id, this.template().name));
  protected readonly unit = computed(() => unitOf(this.template().appliesTo));
  protected readonly unitTitle = computed(() => this.unit()[1].charAt(0).toUpperCase() + this.unit()[1].slice(1));
  protected readonly total = computed(() => this.template().records.reduce((sum, r) => sum + r.records, 0));
  protected readonly count = computed(() => records(this.total(), this.template().appliesTo));
  protected readonly archived = computed(() => archivedWords(this.template(), this.auth.user()?.displayName, this.now()));

  /** ", on version 1", ", on versions 2 and 3": where the records are. */
  protected readonly versions = computed(() => {
    const on = this.template().records.map((r) => r.version).sort((a, b) => a - b);
    if (on.length === 0) {
      return '';
    }

    return on.length === 1 ? `, on version ${on[0]}` : `, on versions ${on.slice(0, -1).join(', ')} and ${on.at(-1)}`;
  });

  /** "all on v1", "on v2 and v3": the manifest strip's versions. */
  protected readonly stripVersions = computed(() => {
    const on = this.template().records.map((r) => `v${r.version}`).sort();
    return on.length === 1 ? `all on ${on[0]}` : `on ${on.slice(0, -1).join(', ')} and ${on.at(-1)}`;
  });

  /** "The component", "Both components", "All 7 systems": what is kept. */
  protected readonly which = computed(() => {
    const [one, many] = this.unit();
    const total = this.total();
    return total === 1 ? `The ${one}` : total === 2 ? `Both ${many}` : `All ${total} ${many}`;
  });

  constructor() {
    afterNextRender(() => {
      this.dialog().nativeElement.showModal();
      this.dialog().nativeElement.querySelector<HTMLElement>('[data-cancel]')?.focus();
    });
    afterNextRender(() => void this.load());
  }

  private async load(): Promise<void> {
    if (this.restoring() || this.total() === 0) {
      return;
    }

    this.loading.set(true);
    try {
      this.list.set(await this.api.records(this.template().id, 1, ARCHIVE_LISTED, null));
    } catch (error) {
      this.problem.set(loadFailure(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected async go(event: Event): Promise<void> {
    event.preventDefault();
    if (this.busy()) {
      return;
    }

    const template = this.template();
    const restoring = this.restoring();
    this.busy.set(true);
    this.problem.set(null);
    try {
      if (restoring) {
        await this.api.restore(template.id);
        this.toasts.show(`${template.name} restored. It’s offered for new ${this.unit()[1]} again.`);
      } else {
        await this.api.archive(template.id);
        this.toasts.show(this.total() === 0 ? `${template.name} archived.` : `${template.name} archived. Its ${this.count()} ${this.total() === 1 ? 'keeps' : 'keep'} working.`);
      }

      this.busy.set(false);
      this.done.emit(!restoring);
      this.dialog().nativeElement.close();
    } catch (error) {
      this.busy.set(false);
      this.problem.set(actionFailure(error, restoring ? 'restore templates' : 'archive templates'));
    }
  }

  protected close(): void {
    if (!this.busy()) {
      this.dialog().nativeElement.close();
    }
  }

  protected cancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }
}
