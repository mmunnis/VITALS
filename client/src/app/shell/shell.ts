import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { signInReasons } from '../auth/sign-in-reason';
import { PreferencesService } from '../preferences/preferences.service';
import { ThemeSwitch } from '../preferences/theme-switch';
import { QuickSearch } from '../search/quick-search';
import { Icon } from '../shared/icon';
import { Toasts } from '../shared/toasts';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { ChangePasswordDialog } from './change-password-dialog';

/**
 * The signed-in frame: the rail with the main screens (and, for Administrators, Admin, the admin screens spec 3.1), the
 * top bar with the search box (sub-project 4 spec 4b) and the user, and the current screen. The user's name is an account
 * menu with only the person's own things (the approved sample admin-overview.html): who they are and their role ladder,
 * Change your password (a dialog loaded when first asked for) and Sign out.
 */
@Component({
  selector: 'app-shell',
  imports: [ChangePasswordDialog, Icon, QuickSearch, RouterOutlet, RouterLink, RouterLinkActive, ThemeSwitch, Toasts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'clickedOutside($event)' },
  template: `
    <div class="app" [class.on-search-page]="onSearchPage()">
      <a class="skip-link" href="#main" (click)="skipToContent($event)">Skip to content</a>
      <nav class="rail" aria-label="Main">
        <a class="rail__logo" routerLink="/" aria-label="VITALS home">
          <span class="logo-mark" aria-hidden="true">V</span>
          <span class="logo-word">VITALS</span>
        </a>
        <div class="rail__nav">
          <a class="rail__link" routerLink="/dashboard" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="7.5" height="9" rx="1"/><rect x="13.5" y="3" width="7.5" height="5" rx="1"/><rect x="13.5" y="11" width="7.5" height="10" rx="1"/><rect x="3" y="15" width="7.5" height="6" rx="1"/></svg>
            Dashboard
          </a>
          <a class="rail__link" routerLink="/systems" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="4" width="18" height="7" rx="1"/><rect x="3" y="13" width="18" height="7" rx="1"/><path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/></svg>
            Systems
          </a>
          <a class="rail__link" routerLink="/knowledge" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><path d="M9 7h6"/></svg>
            Knowledge
          </a>
          <a class="rail__link" routerLink="/search" routerLinkActive ariaCurrentWhenActive="page">
            <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="M20 20l-4.2-4.2"/></svg>
            Search
          </a>
          @if (isAdmin()) {
            <span class="rail__sep" aria-hidden="true"></span>
            <a class="rail__link" routerLink="/admin" routerLinkActive ariaCurrentWhenActive="page">
              <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/></svg>
              Admin
            </a>
          }
        </div>
      </nav>
      <div class="main">
        <header class="topbar">
          <!-- The search box loads just after the frame, so the first screen's bundle stays inside its budget; until then
               the same box is drawn, inert. -->
          @defer (on immediate) {
            <app-quick-search />
          } @placeholder {
            <div class="gsearch" aria-hidden="true">
              <div class="gsearch__bar">
                <div class="gsearch__field"><app-icon name="search" /><span class="gsearch__ghost">Search systems, hosts, problems…</span><span class="kbd">/</span></div>
              </div>
            </div>
          }
          <div class="topbar__spacer"></div>
          <app-theme-switch />
          @if (auth.user(); as user) {
            <div class="user usermenu" #userMenu>
              <button
                class="user__btn"
                type="button"
                id="account-button"
                #accountButton
                aria-haspopup="menu"
                aria-controls="account-menu"
                [attr.aria-label]="user.displayName + ', ' + role() + ', account menu'"
                [attr.aria-expanded]="menuOpen()"
                (click)="toggleMenu()"
                (keydown)="buttonKey($event)"
              >
                <span class="avatar" aria-hidden="true">{{ initials() }}</span>
                <span class="user__txt">
                  <span class="user__name">{{ user.displayName }}</span>
                  <span class="user__role">{{ role() }}</span>
                </span>
                <svg class="ico ico--xs" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 9l6 6 6-6"/></svg>
              </button>
              @if (menuOpen()) {
                <div class="umenu" id="account-menu" role="menu" tabindex="-1" aria-labelledby="account-button" (keydown)="menuKey($event)">
                  <div class="umenu__me" aria-hidden="true">
                    <span class="avatar">{{ initials() }}</span>
                    <span>
                      <span class="umenu__name">{{ user.displayName }}</span>
                      <span class="umenu__sub">{{ user.userName }}</span>
                      @if (user.email) {
                        <span class="umenu__sub">{{ user.email }}</span>
                      }
                    </span>
                    <span class="umenu__role"><span class="rl">@for (cell of ladder(); track cell.letter) {<i [class.on]="cell.on">{{ cell.letter }}</i>}</span>{{ role() }}</span>
                  </div>
                  <hr role="separator">
                  <button role="menuitem" type="button" tabindex="-1" (click)="changePassword()">
                    <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><circle cx="8" cy="15" r="4"/><path d="M11 12l9-9M16.5 6.5l3 3M14 9l2 2"/></svg>
                    Change your password
                  </button>
                  <hr role="separator">
                  <!-- While signing out the item stays focusable (aria-disabled), so the arrow keys still reach it. -->
                  <button role="menuitem" type="button" tabindex="-1" [attr.aria-disabled]="signingOut() ? 'true' : null" (click)="closeMenu(false); signOut()">
                    <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M15 4h4v16h-4"/><path d="M10 8l-4 4 4 4M6 12h11"/></svg>
                    Sign out
                  </button>
                </div>
              }
            </div>
          }
        </header>
        <main class="content" id="main" tabindex="-1" #main>
          <router-outlet />
        </main>
      </div>
    </div>
    <app-toasts />
    <!-- Change your password: the dialog loads the first time it is asked for. -->
    @if (passwordOpen()) {
      @defer (on immediate) {
        <app-change-password-dialog (closed)="passwordClosed()" />
      }
    }
  `,
  styles: `
    .skip-link {
      position: absolute; left: var(--s-2); top: calc(-1 * var(--s-9)); z-index: 60;
      padding: var(--s-2) var(--s-3); background: var(--c-panel); color: var(--c-ink);
      border: var(--line-2) solid var(--c-focus); border-radius: var(--r-1); font-weight: 600;
    }
    .skip-link:focus { top: var(--s-2); }
    .content:focus { outline: none; }
    .app { display: grid; grid-template-columns: var(--rail-w) minmax(0, 1fr); min-height: 100vh; }
    .rail {
      position: sticky; top: 0; height: 100vh; z-index: 30;
      display: flex; flex-direction: column; gap: var(--s-2);
      background: var(--c-rail); color: var(--c-rail-ink);
      border-right: var(--line) solid var(--c-rail-line);
      padding: var(--s-3) var(--s-2);
    }
    .rail :focus-visible { outline-color: var(--c-rail-focus); }
    .rail__logo {
      display: flex; flex-direction: column; align-items: center; gap: var(--s-1);
      padding: var(--s-1) 0 var(--s-3); color: var(--c-rail-ink-strong); text-decoration: none;
      border-bottom: var(--line) solid var(--c-rail-line);
    }
    .rail__logo:hover { color: var(--c-rail-ink-strong); }
    .rail__nav { display: flex; flex-direction: column; gap: var(--s-1); padding-top: var(--s-2); }
    .rail__link {
      position: relative; display: flex; flex-direction: column; align-items: center; gap: var(--s-1);
      padding: var(--s-2) var(--s-1); border-radius: var(--r-1);
      color: var(--c-rail-ink); text-decoration: none;
      font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase;
      transition: background var(--dur) var(--ease), color var(--dur) var(--ease);
    }
    .rail__link .ico { width: var(--icon-md); height: var(--icon-md); }
    .rail__link:hover, .rail__link[aria-current='page'] { color: var(--c-rail-ink-strong); background: var(--c-rail-active); }
    .rail__link[aria-current='page']::before {
      content: ''; position: absolute; left: calc(-1 * var(--s-2)); top: var(--s-2); bottom: var(--s-2);
      width: var(--line-3); background: var(--c-rail-ink-strong);
    }
    .main { min-width: 0; display: flex; flex-direction: column; }
    .topbar {
      position: sticky; top: 0; z-index: 25; height: var(--topbar-h);
      display: flex; align-items: center; gap: var(--s-4); padding: 0 var(--s-6);
      background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline);
    }
    .topbar__spacer { flex: 1 1 0; }
    .user { display: flex; align-items: center; gap: var(--s-2); padding-left: var(--s-4); border-left: var(--line) solid var(--c-hairline); }
    .avatar {
      width: var(--avatar); height: var(--avatar); display: grid; place-items: center; flex: none;
      background: var(--c-block); color: var(--c-on-block); border-radius: var(--r-1);
      font: 700 var(--fs-md)/1 var(--f-label); letter-spacing: var(--tracking-label);
    }
    .user__txt { display: flex; flex-direction: column; }
    .user__name { font-size: var(--fs-sm); font-weight: 600; line-height: var(--lh-tight); }
    .user__role { font-size: var(--fs-xs); color: var(--c-steel); line-height: var(--lh-tight); }
    .content { width: 100%; max-width: var(--content-max); margin: 0 auto; padding: var(--s-6) var(--s-6) var(--s-9); }
    @media (max-width: 900px) {
      .app { grid-template-columns: minmax(0, 1fr); grid-template-rows: auto 1fr; }
      .rail { height: var(--rail-h-m); flex-direction: row; align-items: center; padding: 0 var(--s-2); border-right: 0; border-bottom: var(--line) solid var(--c-rail-line); }
      .rail__logo { flex-direction: row; padding: 0 var(--s-2) 0 0; border-bottom: 0; border-right: var(--line) solid var(--c-rail-line); gap: var(--s-2); }
      .logo-mark { width: var(--avatar); height: var(--avatar); font-size: var(--fs-lg); }
      .rail__nav { flex-direction: row; padding: 0; flex: 1; justify-content: space-around; gap: 0; }
      .rail__link { padding: var(--s-1); font-size: var(--fs-2xs); }
      .rail__link .ico { width: var(--icon-sm); height: var(--icon-sm); }
      .rail__link[aria-current='page']::before { left: var(--s-2); right: var(--s-2); top: auto; bottom: calc(-1 * var(--s-1)); width: auto; height: var(--line-3); }
      .topbar { position: static; padding: 0 var(--s-4); gap: var(--s-2); }
      .user__txt { display: none; }
      .user { padding-left: var(--s-2); }
      .content { padding: var(--s-4) var(--s-4) var(--s-8); }
    }
    @media (max-width: 520px) {
      .rail__logo .logo-word { display: none; }
      /* On a phone the search box gets a full-width row of its own under the top bar's controls; on the Search page,
         which has its own box, it is left out until it opens as a sheet. */
      .topbar { height: auto; flex-wrap: wrap; row-gap: var(--s-2); padding-top: var(--s-2); padding-bottom: var(--s-3); }
    }
  `,
})
export class Shell {
  protected readonly auth = inject(AuthService);
  private readonly preferences = inject(PreferencesService);
  private readonly unsaved = inject(UnsavedChanges);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');

  private readonly userMenu = viewChild<ElementRef<HTMLElement>>('userMenu');
  private readonly accountButton = viewChild<ElementRef<HTMLButtonElement>>('accountButton');

  protected readonly signingOut = signal(false);

  /** The account menu, open or not. */
  protected readonly menuOpen = signal(false);

  protected readonly isAdmin = computed(() => this.auth.user()?.roles.includes('Administrator') ?? false);

  /** The Change your password dialog, asked for from the account menu. */
  protected readonly passwordOpen = signal(false);

  /** The role ladder (R E A), filled up to the person's role: each role includes the ones before it. */
  protected readonly ladder = computed(() => {
    const held = this.auth.user()?.roles.length ?? 0;
    return ['R', 'E', 'A'].map((letter, i) => ({ letter, on: i < held }));
  });

  private readonly url = signal(this.router.url);
  protected readonly onSearchPage = computed(() => pathOf(this.url()) === '/search');

  constructor() {
    // A screen change is silent for a screen reader user unless focus moves: put it on the new screen's heading
    // (h1[data-focus], as the design sample does). Not on the page's first navigation, which the browser announces
    // itself, and not when only the #fragment changes (a record page's outline): that is the same screen.
    let screen = pathOf(this.router.url);
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((event) => {
        this.url.set(event.urlAfterRedirects);
        const path = pathOf(event.urlAfterRedirects);
        const sameScreen = path === screen;
        screen = path;
        if (event.id > 1 && !sameScreen) {
          afterNextRender(
            () => this.host.nativeElement.querySelector<HTMLElement>('h1[data-focus]')?.focus({ preventScroll: true }),
            { injector: this.injector },
          );
        }
      });
  }

  /** "Marcus Lee" → "ML". */
  protected readonly initials = computed(() =>
    (this.auth.user()?.displayName ?? '')
      .split(/\s+/)
      .filter((part) => part.length > 0)
      .slice(0, 2)
      .map((part) => part[0]!.toUpperCase())
      .join(''),
  );

  /** The highest role the user holds (the API lists them lowest first). */
  protected readonly role = computed(() => this.auth.user()?.roles.at(-1) ?? 'No role');

  protected toggleMenu(): void {
    if (this.menuOpen()) {
      this.closeMenu(false);
    } else {
      this.openMenu('first');
    }
  }

  /** The menu opens with its first item focused (its last, from the up arrow), as the sample's menus do. */
  private openMenu(focus: 'first' | 'last'): void {
    this.menuOpen.set(true);
    afterNextRender(() => (focus === 'first' ? this.items()[0] : this.items().at(-1))?.focus(), { injector: this.injector });
  }

  /** Closes the menu; `back` returns the focus to the button (Escape), a click elsewhere leaves it where it went. */
  protected closeMenu(back: boolean): void {
    if (!this.menuOpen()) {
      return;
    }

    this.menuOpen.set(false);
    if (back) {
      this.accountButton()?.nativeElement.focus();
    }
  }

  protected buttonKey(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      this.openMenu(event.key === 'ArrowDown' ? 'first' : 'last');
    }
  }

  /** Arrow keys, Home and End move through the items; Escape closes and goes back to the button; Tab closes. */
  protected menuKey(event: KeyboardEvent): void {
    const items = this.items();
    const at = items.indexOf(document.activeElement as HTMLElement);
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

  protected changePassword(): void {
    this.closeMenu(false);
    this.passwordOpen.set(true);
  }

  /** The dialog closed: the focus goes back to the account button, which opened it. */
  protected passwordClosed(): void {
    this.passwordOpen.set(false);
    this.accountButton()?.nativeElement.focus();
  }

  protected clickedOutside(event: MouseEvent): void {
    if (this.menuOpen() && !this.userMenu()?.nativeElement.contains(event.target as Node)) {
      this.closeMenu(false);
    }
  }

  private items(): HTMLElement[] {
    return [...(this.userMenu()?.nativeElement.querySelectorAll<HTMLElement>('[role="menuitem"]') ?? [])];
  }

  /** The skip link is a button in disguise: a "#main" link would make the router reload the page from the base address. */
  protected skipToContent(event: Event): void {
    event.preventDefault();
    this.main().nativeElement.focus({ preventScroll: true });
  }

  protected async signOut(): Promise<void> {
    if (this.signingOut()) {
      return;
    }

    this.signingOut.set(true);
    try {
      // Unsaved edits on the screen ask first; staying cancels the sign-out.
      if (!(await this.unsaved.release())) {
        return;
      }

      let left = false;
      try {
        // A preference changed a moment ago is saved while the session still exists.
        await this.preferences.flush();
        await this.auth.signOut();
        // The sign-in page confirms it ("You're signed out.").
        left = await this.router.navigateByUrl(`/sign-in?reason=${signInReasons.signedOut}`);
      } finally {
        if (!left) {
          this.unsaved.keep();
        }
      }
    } finally {
      this.signingOut.set(false);
    }
  }
}

/** A URL without its query and fragment: "/systems/42?x=1#sec-vendor" → "/systems/42". */
function pathOf(url: string): string {
  return url.split(/[?#]/)[0] ?? '';
}
