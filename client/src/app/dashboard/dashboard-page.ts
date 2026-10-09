import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, untracked } from '@angular/core';
import { apiBase, type DashboardResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { type DashboardPanelKey, PreferencesService } from '../preferences/preferences.service';
import { CreateDialog } from '../records/create-dialog';
import { AcknowledgeDialog } from '../reminders/acknowledge-dialog';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { DEFAULT_PANEL_SIZE, MAX_PANEL_SIZE, cycleText, longDay, pageSub } from './dashboard-view';
import { ExpiringPanel } from './expiring-panel';
import { IncompletePanel } from './incomplete-panel';
import { RecentPanel } from './recent-panel';
import { ReviewPanel } from './review-panel';

/** The dashboard's panels, by their key in the preferences' page sizes. */
type Panel = 'expiring' | 'review' | 'incomplete' | 'recent';

/**
 * The dashboard (sub-project 5 spec 3 "5a"; the approved sample dashboard.html), the start page: the work queue a
 * person sees when they sign in. Four panels read with one request (`GET dashboard`), each paged on its own with its
 * page size remembered (`pageSizes.dashboard.*`); "Only mine" (remembered as `dashboard.mine`) narrows the first three
 * to the records the person owns or supports, by their account's email, and is turned off, with a note saying why, for
 * an account without one; the review threshold (`dashboard.reviewThresholdDays`) adds records not reviewed in that
 * many days. Each panel keeps showing its last page while the next one loads. Editors get New system, the ways to
 * fill gaps, and Acknowledge on expiring items and overdue reviews (sub-project 5b: the dashboard asks again once one is
 * acknowledged); Readers read.
 */
@Component({
  selector: 'app-dashboard-page',
  imports: [AcknowledgeDialog, CreateDialog, ExpiringPanel, Icon, IncompletePanel, RecentPanel, ReviewPanel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard-page.html',
  styles: `
    .headbar { display: flex; align-items: center; gap: var(--s-3); flex-wrap: wrap; }
    .mine {
      display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 0 var(--s-3); align-items: center;
      padding: var(--s-1) var(--s-3) var(--s-1) var(--s-2); max-width: var(--mine-w);
      border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised);
    }
    .mine .switch { height: var(--control-h-sm); font-weight: 600; }
    .mine__who { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; overflow-wrap: break-word; }
    .mine__who b { color: var(--c-ink); font-weight: 600; }
    .mine.is-on { border-color: var(--c-block); box-shadow: inset 0 0 0 var(--line) var(--c-block); }
    .mine.is-off { border-style: dashed; background: var(--c-panel); }
    .mine.is-off .mine__who { color: var(--c-ink); }
    .switch[aria-disabled='true'] { cursor: not-allowed; color: var(--c-steel); }
    .switch[aria-disabled='true'] .switch__track { border-style: dashed; background: var(--c-panel); }
    .switch[aria-disabled='true'] .switch__track::after { background: var(--c-hairline-strong); }
    .switch:focus-visible { outline-offset: var(--line-2); border-radius: var(--r-1); }
    .dash { display: grid; grid-template-columns: minmax(0, 1fr) var(--dash-side); gap: var(--s-6); align-items: start; }
    .dash__col { display: flex; flex-direction: column; gap: var(--s-6); min-width: 0; }
    @media (max-width: 1280px) { .dash { --dash-side: 340px; } }
    @media (max-width: 1100px) {
      .dash { grid-template-columns: minmax(0, 1fr); }
      .dash__col--side { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-6); align-items: start; }
    }
    @media (max-width: 700px) {
      .dash__col--side { grid-template-columns: minmax(0, 1fr); }
      .mine { max-width: none; width: 100%; }
      .headbar { width: 100%; }
      .headbar .btn { flex: 1 1 auto; }
    }
    @media (forced-colors: active) {
      .mine.is-on { border: var(--line-2) solid CanvasText; }
      .switch:focus-visible { outline: var(--line-2) solid CanvasText; }
    }
  `,
})
export class DashboardPage {
  private readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly lookups = inject(LookupsService);
  private readonly toasts = inject(ToastService);
  private readonly organization = inject(OrganizationService);

  /** Editors and Administrators create systems and fill gaps (the API decides each request). */
  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  protected readonly mine = linkedSignal(() => this.preferences.dashboardMine());
  protected readonly threshold = linkedSignal(() => this.preferences.reviewThresholdDays());
  protected readonly sizes = {
    expiring: this.size('dashboard.expiring'),
    review: this.size('dashboard.review'),
    incomplete: this.size('dashboard.incomplete'),
    recent: this.size('dashboard.recent'),
  };

  /** Each panel's page; what narrows a panel, or its page size, takes it back to its first page. */
  protected readonly pages = {
    expiring: linkedSignal({ source: () => [this.mine(), this.sizes.expiring()], computation: () => 1 }),
    review: linkedSignal({ source: () => [this.mine(), this.threshold(), this.sizes.review()], computation: () => 1 }),
    incomplete: linkedSignal({ source: () => [this.mine(), this.sizes.incomplete()], computation: () => 1 }),
    recent: linkedSignal({ source: () => [this.sizes.recent()], computation: () => 1 }),
  };

  /** Asked once the person's preferences are read, so Only mine and the threshold apply from the first answer. */
  protected readonly dashboard = httpResource<DashboardResponse>(() =>
    this.preferences.ready()
      ? {
          url: `${apiBase}/dashboard`,
          params: {
            mine: this.mine(),
            reviewThresholdDays: this.threshold(),
            expiringPage: this.pages.expiring(),
            expiringPageSize: this.sizes.expiring(),
            reviewPage: this.pages.review(),
            reviewPageSize: this.sizes.review(),
            incompletePage: this.pages.incomplete(),
            incompletePageSize: this.sizes.incomplete(),
            recentPage: this.pages.recent(),
            recentPageSize: this.sizes.recent(),
          },
        }
      : undefined,
  );

  /** The dashboard on screen: the last answer, kept while the next one loads. */
  protected readonly shown = linkedSignal<DashboardResponse | undefined, DashboardResponse | undefined>({
    source: () => (this.dashboard.hasValue() ? this.dashboard.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly failure = computed(() => (this.dashboard.error() ? loadFailure(this.dashboard.error()) : null));
  protected readonly busy = computed(() => this.dashboard.isLoading());

  /** The account's email, once the dashboard has said it; Only mine can't work without one. */
  protected readonly email = computed(() => this.shown()?.email ?? null);
  protected readonly noEmail = computed(() => this.shown() !== undefined && this.email() === null);
  protected readonly mineOn = computed(() => this.mine() && !this.noEmail());

  /** The day, and the organization's name when Settings has one ("Saturday, October 3, 2026 · Riverton County IT"). */
  protected readonly eyebrow = computed(() => {
    const day = this.shown() ? longDay(this.shown()!.today) : 'Dashboard';
    const name = this.organization.name();
    return name ? `${day} · ${name}` : day;
  });
  protected readonly sub = computed(() => {
    const d = this.shown();
    return d ? pageSub(d.systems, d.mine, d.expiring.total + d.review.total + d.incomplete.total === 0) : 'What needs attention, most urgent first.';
  });

  protected readonly cycles = computed(() => cycleText(this.lookups.values('SystemClass')));

  constructor() {
    // A page past a panel's end (its rows went while the person paged) goes to the last page there is.
    effect(() => {
      const answer = this.shown();
      if (!answer) {
        return;
      }

      for (const panel of ['expiring', 'review', 'incomplete', 'recent'] as const) {
        const { total, page, pageSize } = answer[panel];
        const last = Math.max(1, Math.ceil(total / pageSize));
        if (page > last && untracked(this.pages[panel]) === page) {
          this.pages[panel].set(last);
        }
      }
    });
  }

  protected toggleMine(): void {
    if (this.noEmail()) {
      this.toasts.show('Only mine needs an email address on your account.');
      return;
    }

    this.mine.set(!this.mine());
    this.preferences.setDashboardMine(this.mine());
  }

  protected setThreshold(days: number): void {
    this.threshold.set(days);
    this.preferences.setReviewThresholdDays(days);
  }

  protected setPage(panel: Panel, page: number): void {
    this.pages[panel].set(page);
  }

  protected setSize(panel: Panel, size: number): void {
    this.sizes[panel].set(size);
    this.preferences.setPageSize(`dashboard.${panel}`, size);
    this.toasts.show('Rows per page saved for you.');
  }

  private size(key: DashboardPanelKey) {
    return linkedSignal(() => Math.min(MAX_PANEL_SIZE, this.preferences.pageSize(key, DEFAULT_PANEL_SIZE)));
  }
}
