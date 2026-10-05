import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { safeLink } from '../fields/links';
import { telHref } from '../fields/types/contact';
import { asArray, member } from '../fields/values';
import { CopyButton } from '../shared/copy-button';
import { CLOCK, daysFrom, formatShortDay, severityOf } from '../shared/dates';
import { entryAnchor } from './knowledge-entries';
import { WATCH_DAYS } from './record-plate';

/** How many of the newest knowledge entries the panel lists. */
export const TOP_PROBLEMS = 3;

/**
 * The on-call plate beside the record (sub-project 2 spec 3): the production URL, who to call (a component without
 * contacts of its own shows its system's, saying so), the newest problems, and the certificates and secrets that have
 * expired or expire within 30 days (none on an archived record, which reminders leave out).
 */
@Component({
  selector: 'app-on-call',
  imports: [CopyButton, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <aside class="oncall" aria-labelledby="oncall-title">
      <div class="oncall__head">
        <h2 id="oncall-title">On call</h2>
        <span>{{ heading() }}</span>
      </div>
      <div class="oncall__body">
        @if (production(); as url) {
          <div class="oncall__sec">
            <span class="label">Production URL</span>
            <span class="oncall__url">
              <a [href]="url.href" target="_blank" rel="noopener noreferrer">{{ url.text }}<span class="sr-only"> (opens in a new tab)</span></a>
              <app-copy-button [value]="url.text" label="production URL" />
            </span>
          </div>
        }
        <div class="oncall__sec">
          <span class="label">Who to call{{ contacts().from ? ' · from ' + contacts().from : '' }}</span>
          @if (contacts().people.length > 0) {
            <ol class="who">
              @for (person of contacts().people; track $index) {
                <li>
                  <span class="who__name"><span class="who__order">{{ $index + 1 }}</span>{{ person.name }}</span>
                  <span class="who__role">{{ person.role }}</span>
                  @if (person.tel) {
                    <a class="who__tel" [href]="person.tel">{{ person.phone }}</a>
                  } @else if (person.phone) {
                    <span class="who__tel">{{ person.phone }}</span>
                  }
                </li>
              }
            </ol>
          } @else {
            <p class="oncall__note muted">No support contacts recorded yet.</p>
          }
        </div>
        @if (problems().length > 0) {
          <div class="oncall__sec">
            <span class="label">{{ problems().length === 1 ? 'Top problem' : 'Top problems' }}</span>
            <ul class="topkb">
              @for (entry of problems(); track entry.id) {
                <li>
                  <span class="kbtag" aria-hidden="true"><span>KB</span><span>{{ entry.displayNumber.replace('KB-', '') }}</span></span>
                  <a [routerLink]="[]" [fragment]="anchor(entry)"><span class="sr-only">{{ entry.displayNumber }} </span>{{ entry.title }}</a>
                </li>
              }
            </ul>
          </div>
        }
        <div class="oncall__sec">
          <span class="label">Watch</span>
          @if (record().isArchived) {
            <p class="oncall__note muted">Archived records are left out of expiry reminders.</p>
          }
          @for (item of watch(); track $index) {
            <p class="oncall__note">
              <span class="stag" [class.stag--crit]="item.critical" [class.stag--warn]="!item.critical"><span>{{ item.kind }}</span><span>{{ item.days }}</span></span>{{ ' ' }}<span class="mono">{{ item.name }}</span> {{ item.when }}{{ item.on ? ' (' + item.on + ')' : '' }}.
            </p>
          } @empty {
            @if (!record().isArchived) {
              <p class="oncall__note muted">Nothing expires within {{ watchDays }} days.</p>
            }
          }
        </div>
      </div>
    </aside>
  `,
  styles: `:host { display: contents; }`,
})
export class OnCall {
  private readonly now = inject(CLOCK);

  readonly record = input.required<RecordResponse>();

  /** For a component: its system, whose contacts apply when the component has none. */
  readonly system = input<RecordResponse | undefined>();

  /** The record's knowledge entries (its components' included), newest first. */
  readonly entries = input.required<readonly KnowledgeEntry[]>();

  protected readonly watchDays = WATCH_DAYS;

  protected readonly heading = computed(() => {
    const r = this.record();
    const classCode = r.kind === 'system' ? r.classCode : this.system()?.classCode;
    return classCode ? `${r.name} · Class ${classCode}` : r.name;
  });

  /** The first server in Production with a web address. */
  protected readonly production = computed(() => {
    for (const server of asArray(this.record().values['environments'])) {
      const link = safeLink(member(server, 'url'));
      if (member(server, 'environment')?.toLowerCase() === 'production' && link?.external) {
        return { href: link.href, text: member(server, 'url')! };
      }
    }

    return null;
  });

  protected readonly contacts = computed(() => {
    const own = people(this.record().values['supportContacts']);
    const system = this.system();
    if (own.length > 0 || this.record().kind === 'system' || !system) {
      return { people: own, from: null };
    }

    return { people: people(system.values['supportContacts']), from: system.name };
  });

  protected readonly problems = computed(() => this.entries().slice(0, TOP_PROBLEMS));

  /** Nothing on an archived record is watched any more (as its plate and banner say). */
  protected readonly watch = computed(() =>
    this.record()
      .expiring.filter((item) => item.kind !== 'date' && !this.record().isArchived)
      .map((item) => ({ item, days: daysFrom(this.now(), item.expiresOn) }))
      .filter(({ days }) => days <= WATCH_DAYS)
      .map(({ item, days }) => ({
        kind: item.kind === 'certificate' ? 'Cert' : 'Secret',
        days: days < 0 ? 'expired' : `${days} d`,
        critical: severityOf(days) === 'crit',
        name: item.name,
        when: `${days < 0 ? 'expired' : 'expires'} ${formatShortDay(item.expiresOn)}`,
        on: item.recordId === this.record().id ? null : item.recordName,
      })),
  );

  protected anchor(entry: KnowledgeEntry): string {
    return entryAnchor(entry);
  }
}

function people(value: unknown) {
  return asArray(value)
    .filter((contact) => member(contact, 'name') !== null)
    .map((contact) => ({ name: member(contact, 'name')!, role: member(contact, 'role'), phone: member(contact, 'phone'), tel: telHref(member(contact, 'phone')) }));
}
