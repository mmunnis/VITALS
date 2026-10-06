import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Router, RouterLink } from '@angular/router';
import { apiBase, type RecordResponse, type TemplateVersion } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { formatMoment } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
import { actionFailure, conflictOf, isNotFound, loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { summaryLines } from './edit/summaries';
import { type RecordKind, RecordsService } from './records.service';
import { type FieldChange, templateChanges, typeCode } from './template-diff';

/** What the record and edit pages are told after an update (`Handover`, `upgraded`): what moved, what is empty, what to fix. */
export interface UpgradeOutcome {
  readonly templateName: string;
  readonly from: number;
  readonly to: number;
  /** Values that moved to fields added to the record only: where, which field, the value and why. */
  readonly moved: readonly { readonly key: string; readonly where: string; readonly label: string; readonly value: string | null; readonly why: string }[];
  /** The new fields that start empty. */
  readonly empty: readonly string[];
  /** Values that break the new version's rules, by path (the edit page opens with them). */
  readonly errors: Readonly<Record<string, readonly string[]>>;
}

/** "Two", for the notices' counts. */
export function countWord(count: number): string {
  return ['No', 'One', 'Two', 'Three', 'Four', 'Five', 'Six', 'Seven', 'Eight', 'Nine', 'Ten'][count] ?? String(count);
}

/**
 * "Review template update" (/systems/:id/template-update, /components/:id/template-update; spec 2, section 3): the
 * approved change notice. It reads the record and both template versions, says field by field what moving the record
 * to the newest version does to its values (template-diff.ts: nothing is lost), and accepts with `upgrade-template`.
 * Then the record's page opens and lists the values that moved; or, when values break the new rules, the edit page
 * opens with them marked.
 */
@Component({
  selector: 'app-template-update-page',
  imports: [Icon, RouterLink],
  providers: [provideFieldTypes()],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (notFound()) {
      <section class="screen" aria-labelledby="tu-missing">
        <div class="reg">
          <div class="regmsg">
            <span class="slot" aria-hidden="true">?</span>
            <div class="regmsg__body">
              <h1 class="page-title" id="tu-missing" tabindex="-1" data-focus>This record doesn’t exist or was deleted</h1>
              <div class="actions"><a class="btn btn--primary" routerLink="/systems"><app-icon name="systems" />Go to Systems</a></div>
            </div>
          </div>
        </div>
      </section>
    } @else if (problem(); as problem) {
      <section class="screen" aria-labelledby="tu-failed">
        <div class="reg">
          <div class="regmsg">
            <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
            <div class="regmsg__body" role="alert">
              <h1 class="page-title" id="tu-failed" tabindex="-1" data-focus>The template update didn’t load</h1>
              <p>{{ problem }}</p>
              <div class="actions"><button class="btn" type="button" (click)="reload()"><app-icon name="retry" />Try again</button></div>
            </div>
          </div>
        </div>
      </section>
    } @else if (loaded(); as record) {
      <section class="screen" aria-labelledby="tu-title">
        <nav class="crumbs" aria-label="Breadcrumb">
          <a routerLink="/systems">Systems</a>
          @if (record.kind === 'component' && record.systemId) {
            <app-icon name="chev" size="xs" /><a [routerLink]="['/systems', record.systemId]">{{ record.systemName }}</a>
          }
          <app-icon name="chev" size="xs" /><a [routerLink]="recordLink()">{{ record.name }}</a>
          <app-icon name="chev" size="xs" /><span aria-current="page">Template update</span>
        </nav>

        @if (record.templateVersion >= record.templateCurrentVersion) {
          <div class="reg">
            <div class="regmsg">
              <span class="slot" aria-hidden="true"><app-icon name="check" size="md" /></span>
              <div class="regmsg__body">
                <h1 class="page-title" id="tu-title" tabindex="-1" data-focus>{{ record.name }} is up to date</h1>
                <p>It uses version {{ record.templateVersion }} of {{ record.templateName }}, the newest.</p>
                <div class="actions"><a class="btn btn--primary" [routerLink]="recordLink()">View {{ record.kind === 'system' ? 'record' : 'component' }}</a></div>
              </div>
            </div>
          </div>
        } @else if (!view()) {
          <p class="muted" role="status">Loading the two versions…</p>
        } @else {
          @let v = view()!;
          <header class="ecn">
            <div class="plate__strip" aria-hidden="true"><span>VITALS · Template change notice</span><span>{{ v.record.templateName }} · published {{ published() }}</span></div>
            <div class="ecn__body">
              <div class="ecn__rev" role="img" [attr.aria-label]="'From version ' + v.from.version + ' to version ' + v.to.version">
                <span class="ecn__rev-k">Version</span>
                <span class="ecn__vers"><span class="ecn__v ecn__v--old">{{ v.from.version }}</span><app-icon name="arrow" /><span class="ecn__v">{{ v.to.version }}</span></span>
                <span class="ecn__rev-k">{{ v.record.name }} → v{{ v.to.version }}</span>
              </div>
              <div class="ecn__main">
                <div class="ecn__title">
                  <p class="eyebrow">{{ v.record.name }} · {{ v.record.templateName }}</p>
                  <h1 id="tu-title" tabindex="-1" data-focus>Review template update</h1>
                  <p class="plate__desc">
                    Version {{ v.to.version }} of {{ v.record.templateName }} changes some fields. {{ v.record.name }} is on version {{ v.from.version }}. This is
                    what moving it to version {{ v.to.version }} does to {{ v.record.name }}, field by field.
                  </p>
                </div>
                <dl class="ecn__grid">
                  <div class="cell"><dt class="label">Fields added</dt><dd>{{ v.changes.added.length }}<small>{{ addedNote() }}</small></dd></div>
                  <div class="cell"><dt class="label">Fields removed</dt><dd>{{ v.changes.removed.length }}<small>{{ movedNote(v.changes.removed, 'to this record only') }}</small></dd></div>
                  <div class="cell"><dt class="label">Fields changed</dt><dd>{{ v.changes.changed.length }}<small>{{ movedNote(v.changes.changed, 'for a new type') }}</small></dd></div>
                  <div class="cell">
                    <dt class="label">{{ v.record.name }}’s values</dt>
                    <dd>All kept<small>{{ v.changes.moving === 0 ? 'None move' : v.changes.moving === 1 ? '1 moves to a field added to this record only' : v.changes.moving + ' move to fields added to this record only' }}</small></dd>
                  </div>
                </dl>
              </div>
            </div>
          </header>

          <div class="lossless">
            <app-icon name="check" size="md" />
            <div>
              <strong>Nothing on {{ v.record.name }} is lost.</strong>Values in removed fields, and values a field’s new type can’t hold, stay on {{ v.record.name }} as fields added
              to this record only, marked “This record only”.
            </div>
          </div>

          @if (failure(); as failure) {
            <p class="dlg-err" role="alert" id="tu-failure" tabindex="-1"><app-icon name="alert" /><span>{{ failure }}</span></p>
          }

          @for (table of tables(); track table.id) {
            @if (table.rows.length > 0) {
              <section class="rsec" [attr.aria-labelledby]="'h-' + table.id">
                <div class="rsec__head"><h2 class="rsec__title" [id]="'h-' + table.id">{{ table.title }}</h2><span class="count">{{ table.rows.length }}</span></div>
                <div class="rsec__body rsec__body--flush">
                  <table class="chg">
                    <colgroup><col class="c-mark" /><col class="c-field" /><col /></colgroup>
                    <thead>
                      <tr><th scope="col"><span class="sr-only">Change</span></th><th scope="col">{{ table.head }}</th><th scope="col">What happens on {{ v.record.name }}</th></tr>
                    </thead>
                    <tbody>
                      @for (row of table.rows; track row.key) {
                        <tr>
                          <td class="mk" [class]="'mk mk--' + table.mark">
                            <span class="mkblk" aria-hidden="true">{{ table.symbol }}</span><span class="sr-only">{{ table.spoken }}</span>
                          </td>
                          <th scope="row">
                            <span class="chg__name">{{ row.label }}</span>
                            <span class="chg__meta"><span class="tcode">{{ code(row.type) }}</span>{{ row.section }}{{ row.newSection ? ', a new section' : '' }}</span>
                            @if (row.attributes.length > 0) {
                              <dl class="attrs">
                                @for (attribute of row.attributes; track attribute.name) {
                                  <dt class="label">{{ attribute.name }}</dt>
                                  <dd><del>{{ attribute.before }}</del><app-icon name="arrow" size="xs" /><ins>{{ attribute.after }}</ins></dd>
                                }
                              </dl>
                            }
                          </th>
                          <td class="chg__eff">
                            <div class="effect">
                              <span class="effect__k" [class]="'effect__k effect__k--' + row.effect.kind">
                                @if (row.effect.kind === 'keep') {
                                  <app-icon name="check" size="xs" />
                                } @else if (row.effect.kind === 'move') {
                                  <app-icon name="arrow" size="xs" />
                                }
                                {{ row.effect.label }}
                              </span>
                              <span>
                                {{ row.effect.text }}
                                @if (row.effect.value) {
                                  <span class="val">{{ row.effect.value }}</span>
                                }
                              </span>
                            </div>
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </section>
            }
          }

          <div class="savebar" role="region" aria-label="Accept the update">
            <div class="savebar__status">
              @if (accepting()) {
                <span class="dirty"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Moving {{ v.record.name }} to version {{ v.to.version }}</span>
              } @else {
                <span>Accepting moves only {{ v.record.name }}. Other records on {{ v.record.templateName }} move when their editors accept.</span>
              }
            </div>
            <div class="actions">
              <a class="btn" [routerLink]="recordLink()">Not now</a>
              @if (canEdit() && !v.record.isArchived) {
                <button class="btn btn--primary" type="button" [attr.aria-disabled]="accepting() || null" (click)="accept()">
                  @if (accepting()) {
                    <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span>Updating {{ v.record.name }}…</span>
                  } @else {
                    <span>Accept update</span>
                  }
                </button>
              }
            </div>
          </div>
        }
      </section>
    } @else {
      <section class="screen" aria-labelledby="tu-loading">
        <h1 class="sr-only" id="tu-loading" tabindex="-1" data-focus>Loading the template update</h1>
        <p class="muted" role="status">Loading…</p>
      </section>
    }
  `,
})
export class TemplateUpdatePage {
  private readonly records = inject(RecordsService);
  private readonly router = inject(Router);
  private readonly handover = inject(Handover);
  private readonly toasts = inject(ToastService);
  private readonly auth = inject(AuthService);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly id = input.required<string>();
  readonly kind = input.required<RecordKind>();

  private readonly record = httpResource<RecordResponse>(() => `${apiBase}/${this.kind() === 'system' ? 'systems' : 'components'}/${encodeURIComponent(this.id())}`);

  private readonly fromVersion = httpResource<TemplateVersion>(() => {
    const record = this.record.hasValue() ? this.record.value() : undefined;
    return record && record.templateVersion < record.templateCurrentVersion ? `${apiBase}/templates/${record.templateId}/versions/${record.templateVersion}` : undefined;
  });

  private readonly toVersion = httpResource<TemplateVersion>(() => {
    const record = this.record.hasValue() ? this.record.value() : undefined;
    return record && record.templateVersion < record.templateCurrentVersion ? `${apiBase}/templates/${record.templateId}/versions/${record.templateCurrentVersion}` : undefined;
  });

  protected readonly accepting = signal(false);
  protected readonly failure = signal<string | null>(null);

  protected readonly notFound = computed(() => isNotFound(this.record.error()));
  protected readonly problem = computed(() => {
    const error = this.record.error() ?? this.fromVersion.error() ?? this.toVersion.error();
    return error && !this.notFound() ? loadFailure(error) : null;
  });

  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  protected readonly loaded = computed(() => (this.record.hasValue() ? this.record.value() : undefined));

  /** The record with both versions and what the update changes on it, once all three have arrived. */
  protected readonly view = computed(() => {
    const record = this.loaded();
    const from = this.fromVersion.hasValue() ? this.fromVersion.value() : undefined;
    const to = this.toVersion.hasValue() ? this.toVersion.value() : undefined;
    return record && from && to ? { record, from, to, changes: templateChanges(record, from, to, this.types) } : null;
  });

  protected readonly tables = computed(() => {
    const v = this.view();
    if (!v) {
      return [];
    }

    return [
      { id: 'added', title: 'Fields added', head: `Field in version ${v.to.version}`, mark: 'add', symbol: '+', spoken: 'Added', rows: v.changes.added },
      { id: 'removed', title: 'Fields removed', head: `Field in version ${v.from.version}`, mark: 'del', symbol: '−', spoken: 'Removed', rows: v.changes.removed },
      { id: 'changed', title: 'Fields changed', head: 'Field and what changed', mark: 'chg', symbol: 'Δ', spoken: 'Changed', rows: v.changes.changed },
    ];
  });

  protected readonly published = computed(() => {
    const to = this.view()?.to;
    return to ? formatMoment(to.createdAt) : '';
  });

  protected readonly addedNote = computed(() => {
    const v = this.view();
    const name = v?.record.name ?? '';
    const takes = v?.changes.added.filter((change) => change.effect.label.startsWith('Takes over')).length ?? 0;
    return takes === 0 ? 'Each starts empty' : `${takes} take${takes === 1 ? 's' : ''} over ${name}’s own field${takes === 1 ? '' : 's'}`;
  });

  protected readonly recordLink = computed(() => [this.kind() === 'system' ? '/systems' : '/components', this.id()]);

  constructor() {
    const title = inject(Title);
    effect(() => {
      const record = this.record.hasValue() ? this.record.value() : undefined;
      if (record) {
        title.setTitle(`Template update · ${record.name} · VITALS`);
      }
    });
  }

  protected code(type: string): string {
    return typeCode(type);
  }

  protected movedNote(changes: readonly FieldChange[], how: string): string {
    const moving = changes.filter((change) => change.effect.kind === 'move').length;
    return moving === 0 ? 'No value moves' : `${moving} value${moving === 1 ? ' moves' : 's move'} ${how}`;
  }

  protected reload(): void {
    this.record.reload();
    this.fromVersion.reload();
    this.toVersion.reload();
  }

  /** Accepts the update (POST records/{id}/upgrade-template), then shows what moved or what to fix. */
  protected async accept(): Promise<void> {
    const v = this.view();
    if (!v || this.accepting()) {
      return;
    }

    this.accepting.set(true);
    this.failure.set(null);
    try {
      const result = await this.records.upgradeTemplate(v.record.id, v.record.concurrencyStamp);
      const outcome = this.outcome(v.record, result.record, v.changes, v.from.version, v.to.version, result.errors);
      const fix = Object.values(result.errors).flat().length;
      const target = [this.kind() === 'system' ? '/systems' : '/components', v.record.id, ...(fix > 0 ? ['edit'] : [])];
      this.toasts.show(`Updated ${v.record.name} to ${v.record.templateName} v${v.to.version}.${fix > 0 ? ` ${countWord(fix)} value${fix === 1 ? ' needs' : 's need'} fixing.` : ''}`);
      this.handover.give(v.record.id, 'upgraded', outcome);
      if (!(await this.router.navigate(target))) {
        this.handover.take(v.record.id, 'upgraded');
      }
    } catch (error) {
      const conflict = conflictOf(error);
      this.failure.set(
        conflict?.stamp ? `Someone else changed ${v.record.name} since this page opened. The page now shows the update as it is; review it again.` : actionFailure(error, 'update records to a new template version'),
      );
      if (conflict?.stamp) {
        this.record.reload();
      }

      afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#tu-failure')?.focus(), { injector: this.injector });
    } finally {
      this.accepting.set(false);
    }
  }

  /** What the record and edit pages say afterwards: the values that moved (new fields of the record's own), and why. */
  private outcome(
    before: RecordResponse,
    after: RecordResponse,
    changes: ReturnType<typeof templateChanges>,
    from: number,
    to: number,
    errors: Readonly<Record<string, readonly string[]>>,
  ): UpgradeOutcome {
    const known = new Set(before.extraFields.map((field) => field.key));
    const moved = after.extraFields
      .filter((field) => !known.has(field.key))
      .map((field) => ({
        key: field.key,
        where: after.layout.find((section) => section.key === field.section)?.title ?? field.section,
        label: field.label,
        value: summaryLines(field, after.values[field.key], this.types).join(' · ') || null,
        why: changes.removed.some((change) => change.key === field.key) ? 'Removed from the template.' : 'The template field’s type changed.',
      }));
    const empty = changes.added.filter((change) => change.effect.kind === 'fill').map((change) => change.label);
    return { templateName: before.templateName, from, to, moved, empty, errors };
  }
}
