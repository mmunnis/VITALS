import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { UserActivity } from '../api/types';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { activityDays, zoneWords } from './activity-words';

/**
 * An account's Recent activity (the admin screens spec 3.2 and the users sample): its last 20 changes under the
 * reader's days, each with when, what, the kind and what it was about, linking to it. Changes only (sub-project 7,
 * choice 13): "See all in the audit log" opens the Audit log filtered to the person, sign-ins included.
 */
@Component({
  selector: 'app-account-activity',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="act-title">
      <div class="panel__head">
        <h2 class="panel__title" id="act-title">Recent activity</h2>
        @if (items(); as list) {
          <span class="count">{{ list.length }}</span>
          <span class="panel__meta">{{ meta() }}</span>
        }
      </div>
      @if (failure(); as failure) {
        <p class="note note--err" role="alert">{{ failure }}</p>
      } @else if (!items()) {
        <p class="acts__wait">Loading activity…</p>
      } @else if (days().length === 0) {
        <div class="pempty"><span class="pempty__slot" aria-hidden="true">0</span><div><strong>No changes yet</strong><p>{{ you() ? 'You haven’t' : first() + ' hasn’t' }} changed anything in VITALS.</p></div></div>
      } @else {
        <ol class="acts">
          @for (day of days(); track day.day) {
            <li class="acts__day">{{ day.heading }}</li>
            @for (row of day.rows; track $index) {
              <li class="act">
                <span class="act__when">{{ row.time }}</span>
                <span class="ev" [class]="'ev ev--' + row.tone">{{ row.event }}</span>
                <span class="kind">{{ row.kind }}</span>
                <span class="act__rec">
                  @if (row.link) {
                    <a [routerLink]="row.link">{{ row.subject }}</a>
                  } @else {
                    <span>{{ row.subject }}</span>
                  }
                  @if (row.path) {
                    <span class="path"> {{ row.path }}</span>
                  }
                  @if (row.note) {
                    <span class="act__note">{{ row.note }}</span>
                  }
                </span>
              </li>
            }
          }
        </ol>
      }
      <div class="panel__foot">
        <span>The 20 most recent changes, in your own time ({{ zone }}). Sign-ins and everything older are in the audit log.</span>
        @if (userName(); as userName) {
          <a class="seeall" routerLink="/admin/audit" [queryParams]="{ person: userName, via: 'account' }">See all in the audit log<app-icon name="arrow" size="xs" /></a>
        }
      </div>
    </section>
  `,
  styles: `
    :host { --act-when: 64px; --act-what: 150px; --act-kind: 128px; display: block; }
    .panel__meta { font-size: var(--fs-sm); color: var(--c-steel); }
    .acts__day { padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .act { display: grid; grid-template-columns: var(--act-when) var(--act-what) var(--act-kind) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .act:last-child { border-bottom: 0; }
    .act__when { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); }
    .act__rec { min-width: 0; }
    .act__rec a { font-weight: 600; }
    .path { color: var(--c-steel); }
    .act__note { display: block; color: var(--c-steel); font-size: var(--fs-xs); }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--create::before { background: var(--c-go); border-color: var(--c-go); }
    .ev--update::before { background: transparent; }
    .ev--reveal::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .ev--archive::before { background: repeating-linear-gradient(-45deg, var(--c-ink) 0 var(--line), transparent var(--line) var(--s-1)); }
    .ev--export::before { background: var(--c-link); border-color: var(--c-link); }
    .acts__wait, .note { padding: var(--s-4); color: var(--c-steel); }
    .seeall { display: inline-flex; align-items: center; gap: var(--s-1); font-weight: 600; }
    .pempty { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-4); align-items: center; padding: var(--s-5) var(--s-4); }
    .pempty__slot { display: grid; place-items: center; width: var(--spine-w-sm); height: var(--spine-w-sm); border: var(--line-2) dashed var(--c-hairline-strong); border-radius: var(--r-1); font: 700 var(--fs-lg)/1 var(--f-label); color: var(--c-steel); }
    .pempty p { font-size: var(--fs-sm); color: var(--c-steel); }
    @media (max-width: 700px) {
      .act { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-3); }
      .act__rec { flex: 1 1 100%; }
    }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; border-color: CanvasText; } }
  `,
})
export class AccountActivity {
  private readonly now = inject(CLOCK);

  /** The changes, newest first; undefined while they are read. */
  readonly items = input<readonly UserActivity[] | undefined>();
  readonly failure = input<string | null>(null);
  readonly name = input.required<string>();
  /** The page is the reader's own account. */
  readonly you = input(false);

  /** The account's user name, for "See all in the audit log". */
  readonly userName = input<string | null>(null);

  protected readonly zone = zoneWords();
  protected readonly first = computed(() => this.name().trim().split(/\s+/)[0] ?? '');
  protected readonly days = computed(() => activityDays(this.items() ?? [], this.now()));
  protected readonly meta = computed(() => {
    const who = this.you() ? 'you' : this.first();
    return (this.items()?.length ?? 0) >= 20 ? `The last 20 changes ${who} made, newest first` : `Every change ${this.you() ? 'you have' : `${who} has`} made, newest first`;
  });
}
