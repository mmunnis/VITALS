import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { LayoutField, RecordResponse } from '../api/types';
import { FieldValue } from '../fields/field-value';
import { member } from '../fields/values';
import { CLOCK, ago, daysAgo, daysFrom, formatDay, formatShortDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { TemplatesService } from '../shared/templates.service';

/** Certificates and secrets that have expired or expire within this many days are "expiring" on the record page. */
export const WATCH_DAYS = 30;

type Cell =
  | { readonly kind: 'pinned'; readonly field: LayoutField; readonly value: unknown; readonly sub: string | null }
  | { readonly kind: 'text'; readonly label: string; readonly value: string; readonly sub: string | null; readonly mono?: boolean };

/** A fact the page adds to the plate for a kind of record ("Databases: 4 databases, required by 3 systems"). */
export interface PlateFact {
  readonly label: string;
  readonly value: string;
  readonly sub: string | null;
}

/** How the review stands, for the plate's foot. */
export interface ReviewStatus {
  readonly tone: 'crit' | 'warn' | 'go' | 'quiet';
  readonly label: string;
  readonly detail: string | null;
}

/**
 * The record's data plate (the sample's header): the class letter on its dark block, the name with its aliases and
 * description, a grid of facts (pinned fields such as the ServiceNow CI, owner, type, template, last and next review,
 * and what expires soon), and a foot with the last change and the review's state. A component shows the system it is
 * part of, its class "set by" that system, and that system's owner when it has none of its own.
 */
@Component({
  selector: 'app-record-plate',
  imports: [FieldValue, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let r = record();
    <header class="plate">
      <div class="plate__strip" aria-hidden="true">
        <span>VITALS · {{ r.kind === 'system' ? 'System' : 'Component' }} record{{ r.isArchived ? ' · Archived' : '' }}</span>
        @if (organization.name(); as name) {
          <span>{{ name }}</span>
        }
        <span>{{ r.templateName }} template v{{ r.templateVersion }}</span>
      </div>
      <div class="plate__body">
        <div class="plate__class" [class.plate__class--inherited]="r.kind === 'component'" role="img" [attr.aria-label]="classLabel()">
          <span class="plate__class-k">Class</span>
          <span class="plate__class-v">{{ classCode() ?? '–' }}</span>
          <span class="plate__class-f">{{ classFoot() }}</span>
        </div>
        <div class="plate__main">
          <div class="plate__title">
            @if (r.kind === 'component' && r.systemId) {
              <a class="parent" [routerLink]="['/systems', r.systemId]">
                <span class="parent__k">Part of</span>
                <span class="parent__v">
                  @if (classCode()) {
                    <span class="cls" aria-hidden="true">{{ classCode() }}</span>
                  }
                  {{ r.systemName }}
                </span>
              </a>
            }
            <h1 id="rec-title" tabindex="-1" data-focus>{{ r.name }}</h1>
            @if (r.aliases.length > 0) {
              <p class="aliases">
                <span>Also known as</span>
                @for (alias of r.aliases; track alias) {
                  <span class="alias">{{ alias }}</span>
                }
              </p>
            }
            @if (r.shortDescription) {
              <p class="plate__desc">{{ r.shortDescription }}</p>
            }
          </div>
          <dl class="plate__grid">
            @for (cell of cells(); track $index; let last = $last) {
              <div class="cell" [style.grid-column]="last ? lastSpan() : null">
                @switch (cell.kind) {
                  @case ('pinned') {
                    <dt class="label">{{ cell.field.label }}</dt>
                    <dd>
                      <app-field-value [field]="cell.field" [value]="cell.value" />
                      @if (cell.sub) {
                        <span class="cell-sub">{{ cell.sub }}</span>
                      }
                    </dd>
                  }
                  @case ('text') {
                    <dt class="label">{{ cell.label }}</dt>
                    <dd>
                      <span [class.mono]="cell.mono">{{ cell.value }}</span>
                      @if (cell.sub) {
                        <span class="cell-sub">{{ cell.sub }}</span>
                      }
                    </dd>
                  }
                }
              </div>
            }
          </dl>
        </div>
      </div>
      <div class="plate__foot">
        <span class="meta"><app-icon name="history" size="xs" />Last changed {{ changed() }} by {{ r.updatedBy }}</span>
        <span class="meta">
          @if (reminderTag(); as tag) {
            <a class="stag stag--link" [class.stag--warn]="!tag.acknowledged" [class.stag--ack]="tag.acknowledged" [routerLink]="[]" fragment="sec-panel-reminders" [attr.aria-label]="(tag.acknowledged ? 'Reminder acknowledged, ' : 'Reminder open, ') + tag.text">
              <span>{{ tag.acknowledged ? 'Reminder acknowledged' : 'Reminder open' }}</span><span>{{ tag.text }}</span>
            </a>
          }
          @let status = review();
          <span class="stag" [class.stag--crit]="status.tone === 'crit'" [class.stag--outline-warn]="status.tone === 'warn'" [class.stag--go]="status.tone === 'go'" [class.stag--quiet]="status.tone === 'quiet'">
            <span>{{ status.label }}</span>
            @if (status.detail) {
              <span>{{ status.detail }}</span>
            }
          </span>
        </span>
      </div>
    </header>
  `,
  styles: `
    .stag--link { text-decoration: none; }
    .stag--link:hover { box-shadow: inset 0 calc(-1 * var(--line-2)) 0 currentColor; }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
  `,
})
export class RecordPlate {
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);
  protected readonly organization = inject(OrganizationService);
  private readonly now = inject(CLOCK);

  readonly record = input.required<RecordResponse>();

  /** For a component: its system, whose class and (when the component has none) owner apply. */
  readonly system = input<RecordResponse | undefined>();

  /** Facts the page adds for this kind of record, after the review dates. */
  readonly facts = input<readonly PlateFact[]>([]);

  /** A line under a pinned field, by its key ("Instance MSSQLSERVER, port 1433" under a database's name). */
  readonly pinnedNotes = input<Readonly<Record<string, string>>>({});

  /** The record's soonest reminder still open (or acknowledged), as its tag: it links to the Reminders section. */
  readonly reminderTag = input<{ readonly acknowledged: boolean; readonly text: string } | null>(null);

  /** A system's own class; a component takes its system's. */
  protected readonly classCode = computed(() => (this.record().kind === 'system' ? this.record().classCode : this.system()?.classCode) ?? null);

  private readonly cycle = computed(() => this.lookups.find('SystemClass', this.classCode())?.reviewCycleDays ?? null);

  protected readonly classFoot = computed(() =>
    this.record().kind === 'component' ? `Set by ${this.record().systemName}` : this.cycle() ? `${this.cycle()}-day review` : '',
  );

  protected readonly classLabel = computed(() => {
    const parts = [this.classCode() ? `Class ${this.classCode()}` : 'No class'];
    if (this.record().kind === 'component') {
      parts.push(`set by ${this.record().systemName}`);
    }

    if (this.cycle()) {
      parts.push(`reviewed every ${this.cycle()} days`);
    }

    return parts.join(', ');
  });

  protected readonly changed = computed(() => ago(-daysFrom(this.now(), this.record().updatedAt)));

  protected readonly cells = computed<Cell[]>(() => {
    const r = this.record();
    const fields = r.layout.flatMap((section) => section.fields);
    const pinned: Cell[] = r.pinnedFields
      .map((key) => fields.find((f) => f.key === key))
      .filter((field): field is LayoutField => field !== undefined)
      .map((field) => this.pinnedCell(field, r.values[field.key]));
    const template = this.templates.find(r.templateId);
    const type: Cell = { kind: 'text', label: 'Type', value: r.typeCode ? this.lookups.label('SystemType', r.typeCode) : 'Not set', sub: null };
    const newer = r.templateCurrentVersion > r.templateVersion ? `Version ${r.templateCurrentVersion} is available` : null;
    const templateCell: Cell = { kind: 'text', label: 'Template', value: `${r.templateName} (v${r.templateVersion})`, sub: newer ?? template?.description ?? null };
    // As in the samples: pinned fields lead the first row with type and template; without them the owner does.
    const first = pinned.length > 0 ? [...pinned, type, templateCell, this.ownerCell()] : [this.ownerCell(), type, templateCell];
    const facts: Cell[] = this.facts().map((fact) => ({ kind: 'text', ...fact }));
    const cells: Cell[] = [...first, this.lastReviewCell(), this.nextReviewCell(), ...facts];
    return cells.length % 3 === 0 ? cells : [...cells, this.expiringCell()];
  });

  /** The last cell stretches to the end of its row, so the plate's grid has no hole. */
  protected readonly lastSpan = computed(() => {
    const spare = (3 - (this.cells().length % 3)) % 3;
    return spare === 0 ? null : `span ${spare + 1}`;
  });

  protected readonly review = computed<ReviewStatus>(() => {
    const r = this.record();
    if (r.isArchived) {
      return { tone: 'quiet', label: 'Archived', detail: null };
    }

    const due = daysFrom(this.now(), r.nextReviewDue);
    if (due < 0) {
      return { tone: 'crit', label: 'Overdue', detail: `${-due} d` };
    }

    if (due <= 14) {
      return { tone: 'warn', label: `Due in ${due} d`, detail: null };
    }

    return { tone: 'go', label: 'In cycle', detail: r.lastReviewedAt ? `${due} days to review` : `first review in ${due} d` };
  });

  /**
   * A pinned field, shown by its type; a contact (a database's data owner) as its name, with its role and phone under
   * it, as the owner is. A page may add a line under a pinned field.
   */
  private pinnedCell(field: LayoutField, value: unknown): Cell {
    if (field.type === 'contact') {
      const sub = [member(value, 'role'), member(value, 'phone')].filter(Boolean).join(' · ');
      return { kind: 'text', label: field.label, value: member(value, 'name') ?? 'Not set', sub: this.pinnedNotes()[field.key] ?? (sub || null) };
    }

    return { kind: 'pinned', field, value, sub: this.pinnedNotes()[field.key] ?? null };
  }

  private ownerCell(): Cell {
    const r = this.record();
    if (r.ownerName || r.ownerEmail) {
      return { kind: 'text', label: 'Owner', value: r.ownerName ?? r.ownerEmail!, sub: r.ownerName ? r.ownerEmail : null };
    }

    const system = this.system();
    if (r.kind === 'component' && (system?.ownerName || system?.ownerEmail)) {
      return { kind: 'text', label: 'Owner', value: system.ownerName ?? system.ownerEmail!, sub: `Owner of ${system.name}` };
    }

    return { kind: 'text', label: 'Owner', value: 'No owner set', sub: null };
  }

  private lastReviewCell(): Cell {
    const r = this.record();
    if (!r.lastReviewedAt) {
      return { kind: 'text', label: 'Last reviewed', value: 'Not yet', sub: `Added ${formatDay(r.createdAt.slice(0, 10))} by ${r.createdBy}` };
    }

    const days = -daysFrom(this.now(), r.lastReviewedAt);
    return { kind: 'text', label: 'Last reviewed', value: formatDay(r.lastReviewedAt.slice(0, 10)), sub: `${daysAgo(days)}${r.lastReviewedBy ? ` by ${r.lastReviewedBy}` : ''}` };
  }

  private nextReviewCell(): Cell {
    const r = this.record();
    if (r.isArchived) {
      return { kind: 'text', label: 'Next review due', value: 'None', sub: 'Archived records are not reviewed' };
    }

    const due = daysFrom(this.now(), r.nextReviewDue);
    const cycle = this.cycle() ? ` · class ${this.classCode()}, every ${this.cycle()} days` : '';
    const when = due < 0 ? `Overdue by ${-due} ${-due === 1 ? 'day' : 'days'}` : due === 0 ? 'Today' : `In ${due} ${due === 1 ? 'day' : 'days'}`;
    return { kind: 'text', label: 'Next review due', value: formatDay(r.nextReviewDue), sub: `${when}${cycle}` };
  }

  private expiringCell(): Cell {
    const soon = this.record().expiring.filter((e) => e.kind !== 'date' && daysFrom(this.now(), e.expiresOn) <= WATCH_DAYS);
    if (this.record().isArchived || soon.length === 0) {
      return { kind: 'text', label: `Expiring ≤ ${WATCH_DAYS} days`, value: 'None', sub: this.record().isArchived ? 'Archived records are left out' : null };
    }

    const certificates = soon.filter((e) => e.kind === 'certificate').length;
    const secrets = soon.length - certificates;
    const value = [certificates ? `${certificates} ${certificates === 1 ? 'certificate' : 'certificates'}` : '', secrets ? `${secrets} ${secrets === 1 ? 'secret' : 'secrets'}` : '']
      .filter(Boolean)
      .join(' and ');
    return { kind: 'text', label: `Expiring ≤ ${WATCH_DAYS} days`, value, sub: `${soon[0]!.name} · ${formatShortDay(soon[0]!.expiresOn)}` };
  }
}
