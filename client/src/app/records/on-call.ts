import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Subscription } from 'rxjs';
import type { KnowledgeEntry, RecordResponse } from '../api/types';
import { safeLink } from '../fields/links';
import { telHref } from '../fields/types/contact';
import { asArray, member } from '../fields/values';
import { CopyButton } from '../shared/copy-button';
import { CLOCK, daysFrom, formatShortDay, isoDay, severityOf } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { type NeedingSystem, throughText } from './databases';
import { Downloads, ExportService, type OnCallFormat, onCallFileName } from './export.service';
import { entryAnchor } from './knowledge-entries';
import { WATCH_DAYS } from './record-plate';

/** The on-call summary's formats, as its menu offers them (the approved sample's on-call menu). */
export const ON_CALL_FORMATS: readonly { readonly value: OnCallFormat; readonly label: string; readonly good: string }[] = [
  { value: 'html', label: 'HTML', good: 'Opens in any browser, offline' },
  { value: 'pdf', label: 'PDF', good: 'One printed page, for the binder' },
  { value: 'docx', label: 'Word', good: 'One page you can edit' },
  { value: 'md', label: 'Markdown', good: 'For a wiki or a runbook repository' },
];

/** How many of the newest knowledge entries the panel lists. */
export const TOP_PROBLEMS = 3;

/**
 * The on-call plate beside the record (sub-project 2 spec 3): the production URL, who to call (a component without
 * contacts of its own shows its system's, saying so), the newest problems, and the certificates and secrets that have
 * expired or expire within 30 days (none on an archived record, which reminders leave out), or the next one to.
 * A database server's and a database's pages add where to connect, the systems that need them (spec 2 section 9,
 * from the databases' reverse links) and, for a database, its restore procedure. "Export on-call summary" (sub-project
 * 3 spec 3c) opens a menu of formats; choosing one downloads the summary, one printed page, made by the API.
 */
@Component({
  selector: 'app-on-call',
  imports: [CopyButton, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'clickedOutside($event)' },
  template: `
    <aside class="oncall" aria-labelledby="oncall-title">
      <div class="oncall__head">
        <h2 id="oncall-title">On call</h2>
        <span>{{ heading() }}</span>
      </div>
      <div class="oncall__body">
        @if (connect(); as connect) {
          <div class="oncall__sec">
            <span class="label">Connect to</span>
            <span class="oncall__url">
              <span class="mono">{{ connect.host }}</span>
              <app-copy-button [value]="connect.host" [label]="'host name ' + connect.host" />
            </span>
            <p class="oncall__note muted">{{ connect.note }}</p>
          </div>
        }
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
        @if (needs(); as needs) {
          <div class="oncall__sec">
            <span class="label">{{ needsTitle() }}</span>
            @if (needs.length > 0) {
              <ul class="needs">
                @for (system of needs; track system.id) {
                  <li>
                    <span class="cls" [attr.aria-label]="'Class ' + (system.classCode ?? 'not set')">{{ system.classCode ?? '–' }}</span>
                    <a [routerLink]="['/systems', system.id]">{{ system.name }}</a>
                    @if (via(system); as via) {
                      <span class="via">{{ via }}</span>
                    }
                  </li>
                }
              </ul>
            } @else {
              <p class="oncall__note muted">No system links to {{ record().kind === 'system' ? 'its databases' : 'it' }} yet.</p>
            }
          </div>
        }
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
              <p class="oncall__note muted">
                Nothing expires within {{ watchDays }} days.
                @if (next(); as next) {
                  Next: <span class="mono">{{ next.name }}</span> on {{ next.when }}.
                }
              </p>
            }
          }
        </div>
        @if (restore(); as restore) {
          <div class="oncall__sec">
            <span class="label">Restore</span>
            <p class="oncall__note"><a [routerLink]="[]" fragment="sec-restore">Restore procedure</a>{{ restore.steps ? ' · ' + restore.steps + ' steps.' : '' }}</p>
          </div>
        }
      </div>
      <div class="oncall__foot" #foot>
        <button
          class="btn btn--sm"
          type="button"
          #menuButton
          aria-haspopup="menu"
          aria-controls="oc-menu"
          [attr.aria-expanded]="menuOpen()"
          (click)="toggleMenu()"
          (keydown)="buttonKey($event)"
        >
          <span class="oncall__xbtn"><app-icon name="export" size="xs" />Export on-call summary</span><app-icon name="down" size="xs" />
        </button>
        @if (menuOpen()) {
          <div class="xmenu" id="oc-menu">
            <div class="xmenu__head">
              <strong id="oc-menu-k">On-call summary</strong>
              <span>One page: who to call, URLs, the three newest problems, what expires within 30 days.</span>
            </div>
            <ul role="menu" tabindex="-1" aria-labelledby="oc-menu-k" (keydown)="menuKey($event)">
              @for (format of formats; track format.value) {
                <li role="none">
                  <button type="button" role="menuitem" tabindex="-1" [attr.aria-disabled]="preparing() ? 'true' : null" (click)="download(format.value)">
                    <span class="ftype" aria-hidden="true">{{ format.value }}</span>
                    <span class="xmenu__name">{{ format.label }}</span>
                    <span class="xmenu__good">{{ format.good }}</span>
                    <span class="xmenu__end">
                      @if (preparing() === format.value) {
                        <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span><span class="sr-only">Preparing</span>
                      } @else {
                        .{{ format.value }}
                      }
                    </span>
                  </button>
                </li>
              }
            </ul>
            <p class="xmenu__foot"><app-icon name="lock" size="xs" />No secret details: only the names and dates in Watch. The export is logged.</p>
          </div>
        }
      </div>
    </aside>
  `,
  styles: `:host { display: contents; }`,
})
export class OnCall {
  private readonly now = inject(CLOCK);
  private readonly exports = inject(ExportService);
  private readonly downloads = inject(Downloads);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly foot = viewChild.required<ElementRef<HTMLElement>>('foot');
  private readonly menuButton = viewChild.required<ElementRef<HTMLButtonElement>>('menuButton');
  private running: Subscription | null = null;

  protected readonly formats = ON_CALL_FORMATS;
  protected readonly menuOpen = signal(false);

  /** The format being made, while it is. */
  protected readonly preparing = signal<OnCallFormat | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.running?.unsubscribe());
  }

  readonly record = input.required<RecordResponse>();

  /** For a component: its system, whose contacts apply when the component has none. */
  readonly system = input<RecordResponse | undefined>();

  /** The record's knowledge entries (its components' included), newest first. */
  readonly entries = input.required<readonly KnowledgeEntry[]>();

  /** A database server's or a database's host to connect to, with a word on it. */
  readonly connect = input<{ readonly host: string; readonly note: string } | null>(null);

  /** The systems that need a database server's databases, or a database: null on other pages. */
  readonly needs = input<readonly NeedingSystem[] | null>(null);

  /** A database's restore procedure, when it has one: how many steps it has. */
  readonly restore = input<{ readonly steps: number | null } | null>(null);

  protected readonly needsTitle = computed(() => (this.record().kind === 'system' ? 'Systems that need it' : 'Required by'));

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

  /** When nothing is due within the window: the next certificate or secret to expire. */
  protected readonly next = computed(() => {
    const later = this.record()
      .expiring.filter((item) => item.kind !== 'date')
      .map((item) => ({ item, days: daysFrom(this.now(), item.expiresOn) }))
      .filter(({ days }) => days > WATCH_DAYS)
      .sort((a, b) => a.days - b.days)[0];
    return later ? { name: later.item.name, when: formatShortDay(later.item.expiresOn) } : null;
  });

  /** "through the Payroll database", or for a database, "and its Payroll export feed". */
  protected via(system: NeedingSystem): string | null {
    if (this.record().kind === 'system') {
      return `through ${throughText(system.through)}`;
    }

    return system.components.length > 0 ? `and its ${listed(system.components)}` : null;
  }

  protected anchor(entry: KnowledgeEntry): string {
    return entryAnchor(entry);
  }

  protected toggleMenu(): void {
    if (this.menuOpen()) {
      this.closeMenu(false);
    } else {
      this.openMenu('first');
    }
  }

  private openMenu(focus: 'first' | 'last'): void {
    this.menuOpen.set(true);
    afterNextRender(() => (focus === 'first' ? this.items()[0] : this.items().at(-1))?.focus({ preventScroll: true }), { injector: this.injector });
  }

  /** Closes the menu; `back` returns the focus to its button. */
  private closeMenu(back: boolean): void {
    if (!this.menuOpen()) {
      return;
    }

    this.menuOpen.set(false);
    if (back) {
      this.menuButton().nativeElement.focus();
    }
  }

  protected buttonKey(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      this.openMenu(event.key === 'ArrowDown' ? 'first' : 'last');
    }
  }

  /** Arrow keys, Home and End move through the formats; Escape closes and goes back to the button; Tab closes. */
  protected menuKey(event: KeyboardEvent): void {
    const items = this.items();
    const at = items.indexOf(this.foot().nativeElement.ownerDocument.activeElement as HTMLElement);
    const move = { ArrowDown: at + 1, ArrowUp: at - 1 + items.length, Home: 0, End: items.length - 1 }[event.key];
    if (move !== undefined) {
      event.preventDefault();
      items[move % items.length]?.focus();
    } else if (event.key === 'Escape') {
      event.preventDefault();
      this.closeMenu(true);
    } else if (event.key === 'Tab') {
      this.closeMenu(false);
    }
  }

  protected clickedOutside(event: MouseEvent): void {
    if (this.menuOpen() && !this.foot().nativeElement.contains(event.target as Node)) {
      this.closeMenu(false);
    }
  }

  /** Makes the summary in this format and hands it to the browser; the menu closes and a toast says what happened. */
  protected download(format: OnCallFormat): void {
    if (this.preparing()) {
      return;
    }

    const record = this.record();
    this.preparing.set(format);
    this.running = this.exports.onCall(record.id, format, onCallFileName(record.name, isoDay(this.now()), format)).subscribe({
      next: (file) => {
        this.running = null;
        this.preparing.set(null);
        // Closed first: handing the file to the browser clicks a link, which is a click outside the menu.
        this.closeMenu(true);
        this.downloads.save(file);
        this.toasts.show(`Downloaded ${file.fileName}.`);
      },
      error: (error: unknown) => {
        this.running = null;
        this.preparing.set(null);
        this.closeMenu(true);
        this.toasts.show(
          error instanceof HttpErrorResponse && error.status >= 500
            ? 'The on-call summary couldn’t be made. Try again; if it fails again, try another format.'
            : actionFailure(error, 'export this record'),
        );
      },
    });
  }

  private items(): HTMLElement[] {
    return [...this.foot().nativeElement.querySelectorAll<HTMLElement>('[role="menuitem"]')];
  }
}

function people(value: unknown) {
  return asArray(value)
    .filter((contact) => member(contact, 'name') !== null)
    .map((contact) => ({ name: member(contact, 'name')!, role: member(contact, 'role'), phone: member(contact, 'phone'), tel: telHref(member(contact, 'phone')) }));
}

/** "a", "a and b", "a, b and c". */
function listed(names: readonly string[]): string {
  return names.length <= 1 ? (names[0] ?? '') : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`;
}
