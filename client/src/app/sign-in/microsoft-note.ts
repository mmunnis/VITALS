import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { AuthMode } from '../api/types';
import type { MicrosoftOutcome } from '../auth/sign-in-reason';
import { MicrosoftMark } from '../shared/microsoft-mark';

/**
 * Why a Microsoft sign-in brought the person back to the sign-in page (the SSO samples' refusals, sign-in.html): what
 * happened, the Microsoft account it was (except another organization's, which VITALS doesn't read), and what to do. A
 * refusal never says anything about anyone else's account. Cancelling is information; everything else is an error.
 */
@Component({
  selector: 'app-microsoft-note',
  imports: [MicrosoftMark, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="note" [class.note--info]="outcome() === 'cancelled'" [class.note--err]="outcome() !== 'cancelled'">
      @if (outcome() === 'cancelled') {
        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9" /><path d="M12 11v6M12 7.5v.2" /></svg>
      } @else {
        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 3.5L2.5 20h19z" /><path d="M12 10v4.5M12 17.3v.2" /></svg>
      }
      <p id="microsoft-message">
        @switch (outcome()) {
          @case ('cancelled') {
            <strong>Microsoft sign-in didn’t finish.</strong> Nothing changed in VITALS.<span class="note__sub">Sign in with Microsoft to try again.</span>
          }
          @case ('unavailable') {
            <strong>Microsoft sign-in isn’t answering.</strong> VITALS couldn’t reach Microsoft to start your sign-in. Try again in a few minutes.<span class="note__sub">{{ mode() === 'sso' ? 'If it’s urgent, a VITALS administrator can still sign in with a VITALS password.' : 'Meanwhile, you can sign in with a VITALS password below.' }}</span>
          }
          @case ('no-account') {
            <strong>There’s no VITALS account for this Microsoft account.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">VITALS lets in only people an administrator has added. Ask a VITALS administrator to create an account for @if (account(); as email) {<b>{{ email }}</b>} @else {you}, then sign in again.</span>
          }
          @case ('deactivated') {
            <strong>The VITALS account for this Microsoft account is deactivated.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">If you still need VITALS, ask a VITALS administrator to reactivate it.</span>
          }
          @case ('elsewhere') {
            <strong>Your VITALS account is linked to a different Microsoft account.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">If your Microsoft account was replaced, ask a VITALS administrator to unlink the old one. Your next sign-in then links this one.</span>
          }
          @case ('no-group') {
            <strong>Your Microsoft account isn’t in a group that can use VITALS.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">VITALS is open to members of chosen {{ tenantName() ?? 'Microsoft' }} groups. Ask a VITALS administrator to have you added, then sign in again.</span>
          }
          @case ('overage') {
            <strong>VITALS couldn’t check your groups.</strong>
            <ng-container *ngTemplateOutlet="who" />
            <span class="note__sub">Your Microsoft account is in more groups than Microsoft sends at sign-in. Ask a VITALS administrator: in Microsoft Entra ID, the app can send only the groups assigned to it.</span>
          }
          @case ('tenant') {
            <strong>That Microsoft account is from another organization.</strong> VITALS accepts only {{ whose() }} Microsoft accounts.<span class="note__sub">Use your work account, the one you use for email and Teams. If you signed in with a personal account, choose your work one this time.</span>
          }
        }
      </p>
    </div>
    <ng-template #who>
      @if (account(); as email) {
        <span class="msid"><span class="msid__k"><app-microsoft-mark size="xs" />Microsoft</span><span class="msid__v">{{ email }}</span></span>
      }
    </ng-template>
  `,
  styles: `
    :host { display: block; }
    .msid {
      display: flex; align-items: stretch; width: fit-content; max-width: 100%; margin: var(--s-2) 0 var(--s-1);
      border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden;
    }
    .msid__k {
      display: flex; align-items: center; gap: var(--s-1); flex: none; padding: 0 var(--s-2);
      background: var(--c-block); color: var(--c-on-block);
      font: 700 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    .msid__v { min-width: 0; padding: var(--s-1) var(--s-2); font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-ink); overflow-wrap: anywhere; }
    @media (forced-colors: active) { .msid__k { border-right: var(--line) solid; } }
  `,
})
export class MicrosoftNote {
  readonly outcome = input.required<MicrosoftOutcome>();
  /** The Microsoft account the refusal named, when the API still has it for this browser. */
  readonly account = input<string | null>(null);
  readonly mode = input.required<AuthMode>();
  /** The tenant's name, as the Administrator gave it ("Riverton County"). */
  readonly tenantName = input<string | null>(null);
  /** The organization's name from Settings ("Riverton County IT"). */
  readonly organization = input<string | null>(null);

  protected readonly whose = computed(() => (this.organization() ? `${this.organization()}’s` : 'your organization’s'));
}
