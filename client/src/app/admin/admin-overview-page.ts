import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { type AdminOverview, apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { OrganizationService } from '../shared/organization.service';
import { loadFailure } from '../shared/problems';
import { AdminNogo } from './admin-nogo';
import { changeLine, count, dayWords, highestRole, listed, nextRunWords, timeOf } from './admin-words';
import { type Fact, OverviewRow, type Row } from './overview-row';
import { MODE_NAMES, momentWords } from './sign-in-words';
import { auditRow } from './audit-row';

interface Group {
  readonly key: string;
  readonly title: string;
  readonly purpose: string;
  readonly rows: readonly Row[];
}

/**
 * The Administration overview (`/admin`, the admin screens spec 3.1 and the approved sample admin-overview.html): a
 * directory of the admin pages in five groups, each row with what the page is for, its last change and live readouts
 * (`GET admin/overview`). Someone who isn't an Administrator gets an explanation instead, naming the Administrators
 * to ask (`GET administrators`), and the rail has no Admin item for them.
 */
@Component({
  selector: 'app-admin-overview-page',
  imports: [AdminNogo, Icon, OverviewRow],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="screen" aria-labelledby="page-title">
      <div class="page-head">
        <div>
          <p class="eyebrow">{{ organization.name() ?? 'VITALS' }} @if (isAdmin()) {<span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span>}</p>
          <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Administration</h1>
          @if (isAdmin()) {
            <p class="page-sub">Accounts and how people sign in, the lists and templates records are built from, the organization’s own settings, the daily reminders, and the audit log. Each page saves on its own, and every change goes in the audit log.</p>
          }
        </div>
      </div>

      @if (isAdmin()) {
        <section class="reg" aria-labelledby="dir-title">
          <div class="reg__strip" aria-hidden="true">
            <span>VITALS · Administration</span>
            <span>{{ administratorsLine() }}</span>
            <span>9 pages</span>
          </div>
          <h2 class="sr-only" id="dir-title">Administration pages</h2>
          @if (failure(); as failure) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ failure }}</span><button class="btn btn--sm" type="button" (click)="overview.reload()">Try again</button></p>
          }
          @for (group of groups(); track group.key) {
            <div class="dir__grp"><h2 [id]="'g-' + group.key">{{ group.title }}</h2><p>{{ group.purpose }}</p></div>
            <ul [attr.aria-labelledby]="'g-' + group.key">
              @for (row of group.rows; track row.title) {
                <li><app-overview-row [row]="row" /></li>
              }
            </ul>
          }
          <div class="reg__foot"><span>Only Administrators see this area. Everyone else’s rail has no Admin item.</span><span>{{ asOf() }}</span></div>
        </section>
      } @else {
        <app-admin-nogo [role]="role()" />
      }
    </section>
  `,
  styles: `
    .dir__grp { display: flex; align-items: baseline; gap: var(--s-1) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
    .dir__grp h2 { font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .dir__grp p { font-size: var(--fs-sm); color: var(--c-steel); }
    ul + .dir__grp { border-top: var(--line-2) solid var(--c-plate-edge); }
    li:last-child app-overview-row { border-bottom: 0; }
    .reg__foot { display: flex; justify-content: space-between; gap: var(--s-2) var(--s-4); flex-wrap: wrap; }
    @media (max-width: 700px) {
      .reg__strip span:nth-child(2) { display: none; }
      .reg__foot { flex-direction: column-reverse; }
    }
  `,
})
export class AdminOverviewPage {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  protected readonly organization = inject(OrganizationService);

  protected readonly role = computed(() => highestRole(this.auth.user()?.roles ?? []) ?? 'No role');
  protected readonly isAdmin = computed(() => this.role() === 'Administrator');

  /** The readouts, for Administrators only. */
  protected readonly overview = httpResource<AdminOverview>(() => (this.isAdmin() ? `${apiBase}/admin/overview` : undefined));

  protected readonly failure = computed(() => (this.overview.error() ? loadFailure(this.overview.error()) : null));

  protected readonly administratorsLine = computed(() => {
    const admins = this.overview.hasValue() ? this.overview.value().users.administrators : [];
    return admins.length === 0 ? '' : `${count(admins.length, 'Administrator')}: ${listed(admins.map((a) => a.displayName))}`;
  });

  protected readonly asOf = computed(() => (this.overview.hasValue() ? `Facts as of ${timeOf(new Date(this.overview.value().at))}` : ''));

  protected readonly groups = computed<readonly Group[]>(() => {
    const o = this.overview.hasValue() ? this.overview.value() : null;
    const me = this.auth.user()?.id;
    const now = this.now();
    const line = (change: Parameters<typeof changeLine>[0]) => (o ? changeLine(change, me, now) : '');
    const users: Fact[] = o
      ? [
          { label: 'Accounts', value: String(o.users.accounts), small: `${o.users.active} active` },
          { label: 'Administrators', value: String(o.users.administrators.length) },
          ...(o.users.withoutEmail.length > 0
            ? [{ label: 'No email', value: String(o.users.withoutEmail.length), small: o.users.withoutEmail.length === 1 ? o.users.withoutEmail[0]!.displayName : undefined, tone: 'warn' as const }]
            : []),
        ]
      : [];
    const signIn: Fact[] = o
      ? [
          { label: 'Mode', value: MODE_NAMES[o.signIn.mode], kind: 'txt', tone: o.signIn.mode === 'local' ? undefined : 'on' },
          { label: 'Linked to Microsoft', value: String(o.signIn.linked), small: `of ${o.signIn.active}` },
          ...(o.signIn.lastMicrosoftSignIn ? [{ label: 'Last Microsoft sign-in', value: momentWords(o.signIn.lastMicrosoftSignIn.at, now).replace(',', ''), kind: 'txt' as const }] : []),
        ]
      : [];
    const run = o?.reminders.status.lastRun;
    const waiting = o?.reminders.status.waiting ?? 0;
    return [
      {
        key: 'people',
        title: 'People',
        purpose: 'Who can sign in, how they sign in, and what each person can do',
        rows: [
          {
            title: 'Users',
            link: '/admin/users',
            icon: { admin: 'users' },
            purpose: 'Create accounts, set each person’s role, reset passwords, see who is linked to Microsoft, and deactivate people who leave.',
            changed: line(o?.users.lastChange ?? null),
            facts: users,
          },
          {
            title: 'Sign-in',
            link: '/admin/sign-in',
            icon: { admin: 'door' },
            purpose: 'Whether people sign in with a VITALS password, their Microsoft account, or both; the Entra app VITALS uses; and which groups may sign in.',
            changed: line(o?.signIn.lastChange ?? null),
            facts: signIn,
          },
        ],
      },
      {
        key: 'records',
        title: 'Records',
        purpose: 'The choices and shapes every record is built from',
        rows: [
          {
            title: 'Lookups',
            link: '/admin/lookups',
            icon: { admin: 'lookup' },
            purpose: 'The lists people choose from: system types, classes with their review cycles, environments, and link types.',
            changed: line(o?.lookups.lastChange ?? null),
            facts: o ? [{ label: 'Lists', value: String(o.lookups.lists) }, { label: 'Values', value: String(o.lookups.values), small: o.lookups.notOffered > 0 ? `${o.lookups.notOffered} not offered` : undefined }] : [],
          },
          {
            title: 'Templates',
            link: '/admin/templates',
            icon: { shared: 'template' },
            purpose: 'The sections and fields each kind of record starts with: edited as a draft, published as the next version.',
            changed: line(o?.templates.lastChange ?? null),
            facts: o ? [{ label: 'Templates', value: String(o.templates.templates) }, { label: 'Records on an older version', value: String(o.templates.recordsOnOlderVersion) }] : [],
          },
        ],
      },
      {
        key: 'org',
        title: 'Organization',
        purpose: `How VITALS names ${o?.settings.organizationName ?? 'the organization'}, and how its exports look`,
        rows: [
          {
            title: 'Settings',
            link: '/admin/settings',
            icon: { admin: 'org' },
            purpose: 'The organization’s name, the review cycle for records whose class has none, the address every email link starts with, and how long sign-in activity is kept.',
            changed: line(o?.settings.lastChange ?? null),
            facts: o
              ? [{ label: 'Organization', value: o.settings.organizationName ?? 'Not set', kind: 'txt' }, { label: 'Default review', value: String(o.settings.defaultReviewCycleDays), small: 'days' }]
              : [],
          },
          {
            title: 'Export theme',
            link: '/admin/export-theme',
            icon: { shared: 'palette' },
            purpose: 'How exported files look to the people who read them: logo, accent, fonts, footer line and paper.',
            changed: line(o?.exportTheme.lastChange ?? null),
            facts: o ? [{ label: 'Accent', value: o.exportTheme.accent, kind: 'mono', swatch: o.exportTheme.accent }, { label: 'Paper', value: o.exportTheme.paper === 'a4' ? 'A4' : 'Letter', kind: 'txt' }] : [],
          },
        ],
      },
      {
        key: 'rem',
        title: 'Reminders',
        purpose: 'The daily email about expiring items and overdue reviews',
        rows: [
          {
            title: 'Reminder settings',
            link: '/admin/reminders',
            icon: { shared: 'bell' },
            purpose: 'Turn the email on or off, and set the mail relay, the sender, the time it goes out and the reminder windows.',
            changed: line(o?.reminders.lastChange ?? null),
            facts: o
              ? [
                  { label: 'Reminders', value: o.reminders.enabled ? 'On' : 'Off', kind: 'txt', tone: o.reminders.enabled ? 'on' : undefined },
                  ...(o.reminders.status.nextRunAt ? [{ label: 'Next run', value: nextRunWords(o.reminders.status.nextRunAt, now), kind: 'txt' as const }] : []),
                ]
              : [],
          },
          {
            title: 'Reminders log',
            link: '/admin/reminders/log',
            icon: { shared: 'log' },
            purpose: 'Every digest sent, every delivery that failed and when it will be tried again, and every acknowledgement.',
            changed: !o ? '' : run ? `Last run ${dayWords(new Date(run.startedAt), now)} at ${timeOf(new Date(run.startedAt))}, on ${run.server}` : 'No run yet',
            facts: o
              ? [
                  { label: 'Not delivered', value: String(waiting), small: waiting > 0 ? 'will retry' : undefined, tone: waiting > 0 ? 'crit' : undefined },
                  { label: 'Last 30 days', value: String(o.reminders.status.digestsLast30Days), small: o.reminders.status.digestsLast30Days === 1 ? 'digest' : 'digests' },
                ]
              : [],
          },
        ],
      },
      {
        key: 'audit',
        title: 'Audit',
        purpose: 'Who changed what and when, and every sign-in',
        rows: [auditRow(o?.audit ?? null, now)],
      },
    ];
  });
}
