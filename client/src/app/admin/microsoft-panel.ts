import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { UserDetail } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { dayWords, longDate, timeOf } from './admin-words';
import { MicrosoftPatch } from './microsoft-patch';
import { MicrosoftTag } from './microsoft-tag';
import { MODE_NAMES, momentWords } from './sign-in-words';
import { firstName, linkEventWords, microsoftLead, signsInWith } from './users-words';

/**
 * An account's Microsoft sign-in (the SSO samples, users-linking.html): whether it is linked and to which Microsoft
 * account, drawn as two jacks and the cord between them (the VITALS account, the Microsoft identity, plugged together or
 * not); when it was linked, its last Microsoft sign-in and how the person signs in now; its link history (linking,
 * unlinking, refused Microsoft sign-ins that named it); a notice when a different Microsoft account tried it; and Unlink.
 */
@Component({
  selector: 'app-microsoft-panel',
  imports: [Icon, MicrosoftPatch, MicrosoftTag, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel mspanel" aria-labelledby="ms-t">
      <div class="panel__head">
        <h2 class="panel__title" id="ms-t" tabindex="-1">Microsoft sign-in</h2>
        <app-ms-tag [kind]="tag().kind" [label]="tag().label" />
      </div>
      @if (tried(); as event) {
        <div class="notice notice--warn notice--stack">
          <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="alert" /></span><span class="notice__small">Refused</span></div>
          <div class="notice__txt">
            <h2>A different Microsoft account tried to sign in as {{ first() }} {{ day(event.at) }}</h2>
            <p>
              At {{ time(event.at) }}, Microsoft signed someone in as <span class="mono">{{ event.email }}</span> with a new object ID, and VITALS refused, because this account is linked to another one.
              If {{ first() }}’s Microsoft account was replaced, unlink the old one: the new one links at {{ first() }}’s next sign-in. If not, ask whoever runs Entra about the new account.
            </p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="unlink.emit()"><app-icon name="unlink" size="xs" />Unlink {{ first() }}</button></div>
        </div>
      }
      <p class="mslink__lead">{{ lead().main }}@if (lead().email; as email) {<span class="mono">{{ email }}</span>}{{ lead().tail }}<small>{{ lead().small }}</small></p>
      <app-microsoft-patch [detail]="detail()" (addEmail)="addEmail.emit()" />
      <dl class="plate__grid mslink__facts">
        <div class="cell"><dt class="label">Linked</dt><dd>@if (user().microsoft?.linkedAt; as at) {{{ linkedOn(at) }}<span class="cell-sub">At the first Microsoft sign-in</span>} @else {Not yet}</dd></div>
        <div class="cell"><dt class="label">Last Microsoft sign-in</dt><dd>{{ detail().microsoft.lastSignInAt ? moment(detail().microsoft.lastSignInAt!) : 'Never' }}</dd></div>
        <div class="cell"><dt class="label">Signs in with</dt><dd>{{ signsIn() }}<span class="cell-sub">Sign-in is {{ modeName() }} · <a routerLink="/admin/sign-in">Sign-in settings</a></span></dd></div>
      </dl>
      <div class="lhist__head"><h3 id="lh-t">Link history</h3><span>Linking, unlinking and refused Microsoft sign-ins for this account. All are in the audit log too.</span></div>
      <ul class="lhist" aria-labelledby="lh-t">
        @for (entry of history(); track $index) {
          <li><span class="lhist__when">{{ entry.when }}</span><span [class]="'ev ev--' + entry.kind">{{ entry.label }}</span><span class="lhist__what">{{ entry.what }}@if (entry.about) {<small class="mono">{{ entry.about }}</small>}</span></li>
        } @empty {
          <li><span class="lhist__when">—</span><span class="ev ev--next">Nothing yet</span><span class="lhist__what">{{ user().email ? first() + ' hasn’t signed in with Microsoft.' : 'With no email, there’s nothing for Microsoft to match.' }}</span></li>
        }
      </ul>
      <div class="panel__foot">
        <span>Linking and unlinking go in the audit log. Unlinking doesn’t sign {{ first() }} out.</span>
        @if (user().microsoft) {
          <button class="btn" type="button" (click)="unlink.emit()"><app-icon name="unlink" />Unlink</button>
        }
      </div>
    </section>
  `,
  styles: `
    :host { --lhist-when: 132px; --lhist-ev: 96px; display: block; }
    .mspanel .notice { margin: var(--s-4) var(--s-5) 0; }
    .notice--stack { grid-template-columns: auto minmax(0, 1fr); }
    .notice--stack .notice__act { grid-column: 1 / -1; justify-content: flex-start; border-top: var(--line) solid var(--c-hairline); }
    .mslink__lead { padding: var(--s-4) var(--s-5) 0; font-size: var(--fs-base); font-weight: 600; }
    .mslink__lead .mono { font-weight: 500; }
    .mslink__lead small { display: block; margin-top: var(--s-0); font-size: var(--fs-sm); color: var(--c-steel); font-weight: 400; }
    .mslink__facts { grid-template-columns: repeat(3, minmax(0, 1fr)); border-top: var(--line) solid var(--c-hairline); }
    .lhist__head { display: flex; align-items: baseline; gap: var(--s-2) var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-top: var(--line) solid var(--c-hairline); border-bottom: var(--line) solid var(--c-hairline); }
    .lhist__head h3 { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .lhist__head span { font-size: var(--fs-xs); color: var(--c-steel); }
    .lhist li { display: grid; grid-template-columns: var(--lhist-when) var(--lhist-ev) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .lhist li:last-child { border-bottom: 0; }
    .lhist__when { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); }
    .lhist__what small { display: block; color: var(--c-steel); font-size: var(--fs-xs); overflow-wrap: anywhere; }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--link::before { background: var(--c-go); border-color: var(--c-go); }
    .ev--unlink::before, .ev--next::before { background: transparent; border-style: dashed; }
    .ev--fail::before { background: var(--c-red); border-color: var(--c-red); }
    @media (max-width: 760px) { .mslink__facts { grid-template-columns: minmax(0, 1fr); } }
    @media (max-width: 700px) { .lhist li { display: flex; flex-wrap: wrap; } .lhist__what { flex: 1 1 100%; } .mspanel .notice { margin: var(--s-3) var(--s-4) 0; } }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; border-color: CanvasText; } }
  `,
})
export class MicrosoftPanel {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);

  readonly detail = input.required<UserDetail>();

  /** Unlink, from the foot or the notice: the page asks first. */
  readonly unlink = output();
  /** "Add Rob’s email": the page opens Edit at the email. */
  readonly addEmail = output();

  protected readonly user = computed(() => this.detail().user);
  protected readonly first = computed(() => firstName(this.user().displayName));
  protected readonly modeName = computed(() => MODE_NAMES[this.detail().microsoft.mode]);
  protected readonly lead = computed(() => microsoftLead(this.detail(), this.auth.user()?.id, this.now()));
  protected readonly signsIn = computed(() => signsInWith(this.detail()));

  protected readonly tag = computed(() =>
    this.user().microsoft ? { kind: 'on' as const, label: 'Linked' } : this.user().email ? { kind: 'off' as const, label: 'Not linked' } : { kind: 'no' as const, label: 'Can’t link' },
  );

  protected readonly history = computed(() =>
    this.detail().microsoft.history.map((event) => ({ when: momentWords(event.at, this.now()), ...linkEventWords(event, this.user(), this.auth.user()?.id) })),
  );

  /** The newest entry, when it is a different Microsoft account refused while this one is linked. */
  protected readonly tried = computed(() => {
    const newest = this.detail().microsoft.history[0];
    return this.user().microsoft && newest?.kind === 'refused' && newest.reason === 'linkedElsewhere' ? newest : null;
  });

  protected day(at: string): string {
    return dayWords(new Date(at), this.now());
  }

  protected time(at: string): string {
    return timeOf(new Date(at));
  }

  protected linkedOn(at: string): string {
    return `${longDate(new Date(at))}, ${timeOf(new Date(at))}`;
  }

  protected moment(at: string): string {
    return momentWords(at, this.now());
  }
}
