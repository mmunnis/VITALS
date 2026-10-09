import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase } from '../api/types';
import { AuthService } from '../auth/auth.service';

export type Theme = 'system' | 'light' | 'dark';

/** The dashboard's panels, by their key in `pageSizes` (sub-project 5 spec 3 "5a": `pageSizes.dashboard.*`). */
export type DashboardPanelKey = 'dashboard.expiring' | 'dashboard.review' | 'dashboard.incomplete' | 'dashboard.recent';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge' | 'search' | 'reminders.log' | 'users' | 'templates.records' | DashboardPanelKey;

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;

/** How long changes are collected before they are saved together. */
export const SAVE_DELAY_MS = 400;

export const DEFAULT_PAGE_SIZE = 25;

/** The longest review threshold the dashboard takes, in days (ten years). */
export const MAX_REVIEW_THRESHOLD_DAYS = 3650;

/**
 * The signed-in user's preferences (spec 4.5, sub-project 2 spec 4). They are read from `me/preferences` as soon as the
 * session is known (at startup, and after every sign-in) and forgotten at sign-out, so a shared machine never shows the
 * last user's choices. A change applies at once and is saved a moment later with any other change made meanwhile: the
 * whole object is sent with PUT, so the last write wins and keys this client doesn't know are kept as they were read.
 * Changes are kept apart from what was read until they are saved, so a change made before the preferences arrive (or
 * after reading them failed) is laid over them rather than replacing them; nothing is saved until they have been read.
 * The theme is applied to `<html data-theme>`: "light" or "dark", or no attribute for "system".
 */
@Injectable({ providedIn: 'root' })
export class PreferencesService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly document = inject(DOCUMENT);
  /** What the API last said is stored. */
  private readonly server = signal<Preferences>({});

  /** Changes made here and not saved yet. */
  private readonly local = signal<Preferences>({});

  /** The preferences as they apply now: the stored ones with this page's changes over them (page sizes merged by list). */
  private readonly stored = computed<Preferences>(() => {
    const server = this.server();
    const local = this.local();
    const pageSizes = { ...asObject(server['pageSizes']), ...asObject(local['pageSizes']) };
    return { ...server, ...local, ...(Object.keys(pageSizes).length > 0 ? { pageSizes } : {}) };
  });

  /**
   * Whether this user's preferences have been read (or reading them failed, so the defaults apply): screens that start
   * from a preference, such as the dashboard's Only mine, wait for it rather than ask twice.
   */
  readonly ready = signal(false);

  private loadedFor: string | null = null;
  private loaded = false;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private saving: Promise<void> = Promise.resolve();
  private queued = 0;

  readonly theme = computed<Theme>(() => {
    const theme = this.stored()['theme'];
    return theme === 'light' || theme === 'dark' ? theme : 'system';
  });

  constructor() {
    effect(() => {
      const theme = this.theme();
      const root = this.document.documentElement;
      if (theme === 'system') {
        root.removeAttribute('data-theme');
      } else {
        root.setAttribute('data-theme', theme);
      }
    });

    // Signing in (or in as someone else) reads that user's preferences; signing out forgets them.
    effect(() => {
      const userId = this.auth.user()?.id ?? null;
      untracked(() => {
        if (userId === null) {
          this.forget();
        } else if (userId !== this.loadedFor) {
          void this.load();
        }
      });
    });
  }

  /** The dashboard's "Only mine" (`dashboard.mine`): off unless it was turned on. */
  readonly dashboardMine = computed(() => this.stored()['dashboard.mine'] === true);

  /**
   * The dashboard's review threshold (`dashboard.reviewThresholdDays`): records not reviewed in this many days also need
   * review. 0, off, unless it is a whole number of days from 1 to 3,650.
   */
  readonly reviewThresholdDays = computed(() => {
    const days = this.stored()['dashboard.reviewThresholdDays'];
    return typeof days === 'number' && Number.isInteger(days) && days >= 1 && days <= MAX_REVIEW_THRESHOLD_DAYS ? days : 0;
  });

  /** The remembered page size of a list, or `fallback` when there is none (or it isn't a usable number). */
  pageSize(list: ListKey, fallback = DEFAULT_PAGE_SIZE): number {
    const size = asObject(this.stored()['pageSizes'])[list];
    return typeof size === 'number' && Number.isInteger(size) && size >= 1 && size <= 200 ? size : fallback;
  }

  setTheme(theme: Theme): void {
    this.change({ theme });
  }

  setPageSize(list: ListKey, size: number): void {
    this.change({ pageSizes: { ...asObject(this.local()['pageSizes']), [list]: size } });
  }

  setDashboardMine(on: boolean): void {
    this.change({ 'dashboard.mine': on });
  }

  /** 0 turns the threshold off. */
  setReviewThresholdDays(days: number): void {
    this.change({ 'dashboard.reviewThresholdDays': days });
  }

  /** Reads the signed-in user's preferences. Never fails: without them the defaults apply. */
  async load(): Promise<void> {
    const user = this.auth.user();
    if (!user) {
      return;
    }

    this.loadedFor = user.id;
    try {
      const preferences = await firstValueFrom(this.http.get<Preferences>(`${apiBase}/me/preferences`));
      // A different user may have signed in meanwhile. Changes made while they loaded stay laid over them.
      if (this.loadedFor === user.id) {
        this.server.set(asObject(preferences));
        this.loaded = true;
      }
    } catch {
      // The defaults apply; the next save reads them again first.
    } finally {
      if (this.loadedFor === user.id) {
        this.ready.set(true);
      }
    }
  }

  /** Saves a waiting change now, and waits for it and every save queued before it: call before signing out. */
  async flush(): Promise<void> {
    if (this.timer !== undefined) {
      clearTimeout(this.timer);
      this.timer = undefined;
      this.save();
    }

    await this.saving;
  }

  private change(patch: Preferences): void {
    this.local.update((current) => ({ ...current, ...patch }));
    clearTimeout(this.timer);
    this.timer = setTimeout(() => {
      this.timer = undefined;
      this.save();
    }, SAVE_DELAY_MS);
  }

  private save(): void {
    // One save at a time, in the order the changes were made: a late answer can never bring back an earlier choice.
    // A save with nothing before it starts at once.
    const run = this.queued === 0 ? this.send() : this.saving.then(() => this.send());
    this.queued++;
    this.saving = run.finally(() => {
      this.queued--;
    });
  }

  /**
   * Sends the preferences with this page's changes. When they were never read (the read failed), they are read first,
   * so a save can never replace keys it hasn't seen; if they still can't be read, the changes wait for the next save.
   * A failed save keeps the changes on this page too.
   */
  private async send(): Promise<void> {
    if (!this.loaded) {
      await this.load();
      if (!this.loaded) {
        return;
      }
    }

    const body = this.stored();
    const sent = this.local();
    try {
      await firstValueFrom(this.http.put<Preferences>(`${apiBase}/me/preferences`, body));
      if (this.loadedFor !== null) {
        this.server.set(body);
        // A change made while this one was on its way stays, for its own save.
        if (this.local() === sent) {
          this.local.set({});
        }
      }
    } catch {
      // Kept for the next save.
    }
  }

  private forget(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
    this.loadedFor = null;
    this.loaded = false;
    this.ready.set(false);
    this.server.set({});
    this.local.set({});
  }
}

function asObject(value: unknown): Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : {};
}
