import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import type { AuthMode } from '../api/types';
import { MicrosoftMark } from '../shared/microsoft-mark';
import { MODE_NAMES } from './sign-in-words';

const MODES: readonly { readonly mode: AuthMode; readonly help: string }[] = [
  { mode: 'local', help: 'VITALS user names and passwords only, as today. Nothing depends on Microsoft.' },
  { mode: 'hybrid', help: 'Sign in with Microsoft, or with a VITALS password. Use it to try Microsoft sign-in while passwords still work.' },
  { mode: 'sso', help: 'Everyone signs in with Microsoft. Administrators keep a VITALS password, behind a small link, for when Microsoft isn’t working.' },
];

/**
 * The three modes as plates (the admin sample's 01), each with a small picture of the sign-in page as that mode draws it:
 * the Legend plate reduced to its bars. The mode in use says so; Hybrid and SSO only wait for Microsoft Entra ID (02).
 * Radio buttons: the arrow keys move between them.
 */
@Component({
  selector: 'app-sign-in-modes',
  imports: [MicrosoftMark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="mpick">
      @for (option of modes; track option.mode) {
        <label class="mplate">
          <input type="radio" name="mode" [value]="option.mode" [checked]="mode() === option.mode" [disabled]="locked() || (option.mode !== 'local' && !ready())" (change)="modeChange.emit(option.mode)" />
          <span class="mscene" aria-hidden="true">
            <span class="mscene__legend">@for (letter of letters; track $index) {<span>{{ letter }}</span>}</span>
            <span class="mscene__side">
              <span class="mscene__t">Sign in</span>
              @switch (option.mode) {
                @case ('local') { <span class="mb"></span><span class="mb"></span><span class="mb mb--go"></span> }
                @case ('hybrid') { <span class="mb mb--ms"><app-microsoft-mark size="xs" /></span><span class="mb mb--or"></span><span class="mb"></span><span class="mb"></span><span class="mb mb--go"></span> }
                @case ('sso') { <span class="mb mb--msgo"><app-microsoft-mark size="xs" /></span><span class="mb mb--link"></span> }
              }
            </span>
          </span>
          <span class="mplate__txt">
            <b>{{ names[option.mode] }}@if (saved() === option.mode) {<span class="mplate__now">In use</span>}</b>
            <small>{{ option.help }}</small>
            @if (!locked() && option.mode !== 'local' && !ready()) {
              <span class="mplate__need">Fill in Microsoft Entra ID (02) first.</span>
            }
          </span>
        </label>
      }
    </div>
  `,
  styles: `
    :host { --mscene-h: 104px; --mscene-legend: 20px; --mscene-bar: 8px; display: block; }
    .mpick { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-2); }
    .mplate { position: relative; display: flex; flex-direction: column; gap: var(--s-2); padding: var(--s-2) var(--s-2) var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; min-width: 0; }
    .mplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .mplate__txt { display: flex; flex-direction: column; gap: var(--s-0); padding: 0 var(--s-1); }
    .mplate b { display: flex; align-items: center; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .mplate b::after { content: ''; margin-left: auto; width: var(--lamp); height: var(--lamp); flex: none; border: var(--line) solid var(--c-steel); border-radius: var(--r-1); }
    .mplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.4; }
    .mplate:hover { border-color: var(--c-ink); }
    .mplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .mplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .mplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .mplate:has(input:disabled) { cursor: default; border-style: dashed; }
    .mplate:has(input:disabled):not(:has(input:checked)) .mscene { opacity: 0.55; }
    .mplate__now { display: inline-flex; padding: 0 var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-ink); }
    .mplate__need { font-size: var(--fs-xs); color: var(--c-ink); font-weight: 600; }
    .mscene { display: grid; grid-template-columns: var(--mscene-legend) minmax(0, 1fr); height: var(--mscene-h); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); overflow: hidden; background: var(--c-panel); }
    .mscene__legend { display: grid; grid-template-rows: repeat(6, minmax(0, 1fr)); background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-amber); }
    .mscene__legend span { display: grid; place-items: center; font: 700 var(--fs-3xs)/1 var(--f-label); border-bottom: var(--line) solid var(--c-rail-line); }
    .mscene__legend span:last-child { border-bottom: 0; }
    .mscene__side { display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); padding: var(--s-2) var(--s-3); min-width: 0; }
    .mscene__t { font: 700 var(--fs-md)/1 var(--f-label); color: var(--c-ink); margin-bottom: var(--s-0); }
    .mb { display: flex; align-items: center; justify-content: center; height: var(--mscene-bar); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); }
    .mb--go { background: var(--c-link); border-color: var(--c-link); }
    .mb--ms { height: calc(var(--mscene-bar) + var(--s-1)); color: var(--c-ink); }
    .mb--msgo { height: calc(var(--mscene-bar) * 2); background: var(--c-link); border-color: var(--c-link); color: var(--c-on-link); }
    .mb--or { height: var(--line); border: 0; background: var(--c-hairline-strong); margin: var(--s-0) var(--s-3); }
    .mb--link { align-self: center; width: 46%; height: var(--line); border: 0; background: var(--c-steel); margin-top: var(--s-1); }
    @media (max-width: 900px) {
      .mpick { grid-template-columns: minmax(0, 1fr); }
      .mplate { display: grid; grid-template-columns: minmax(0, 11rem) minmax(0, 1fr); align-items: center; gap: var(--s-3); }
    }
    @media (max-width: 520px) { .mplate { grid-template-columns: minmax(0, 7.5rem) minmax(0, 1fr); align-items: start; padding: var(--s-2); } }
    @media (forced-colors: active) {
      .mplate:has(input:checked) { outline: var(--line-3) solid Highlight; outline-offset: calc(-1 * var(--line-3)); }
      .mscene__legend, .mb--go, .mb--msgo { forced-color-adjust: none; }
    }
  `,
})
export class SignInModes {
  /** The mode chosen on the page. */
  readonly mode = input.required<AuthMode>();
  /** The mode in use (saved). */
  readonly saved = input.required<AuthMode>();
  /** Set by configuration: read-only. */
  readonly locked = input(false);
  /** Microsoft Entra ID has what Microsoft sign-in needs. */
  readonly ready = input(false);

  readonly modeChange = output<AuthMode>();

  protected readonly modes = MODES;
  protected readonly names = MODE_NAMES;
  protected readonly letters = ['V', 'I', 'T', 'A', 'L', 'S'];
}
