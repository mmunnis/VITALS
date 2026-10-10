import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../shared/icon';
import { MarkLamp } from './mark';
import { SaveDetail } from './save-detail';
import type { SaveContext, SaveView } from './save-view';

/**
 * One save on the spine (the samples' `.hent`): the time, the lamp, what happened (a button that opens it), what it was
 * about, and who; opened, its detail under it. The whole row is the save; only its sentence and the chevron open it.
 */
@Component({
  selector: 'app-save-entry',
  imports: [Icon, MarkLamp, RouterLink, SaveDetail],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { role: 'listitem', class: 'hent', '[class.is-open]': 'open()', '[id]': 'id()' },
  template: `
    @let v = view();
    <span class="hent__when">{{ v.time }}</span>
    <span class="hent__spine"><app-mark [kind]="v.mark" /></span>
    <div class="hent__main">
      <button class="hent__sum" type="button" [attr.aria-expanded]="open()" [attr.aria-controls]="id() + '-d'" [id]="id() + '-s'" (click)="toggled.emit()">
        @for (part of v.summary; track $index) {
          @if (part.mono) {
            <span class="mono">{{ part.text }}</span>
          } @else {
            {{ part.text }}
          }
        }
      </button>
      <p class="hent__meta">
        @for (part of v.meta; track $index) {
          @switch (part.kind) {
            @case ('tag') { <span class="kind">{{ part.text }}</span> }
            @case ('area') { <span class="areatag">{{ part.text }}</span> }
            @case ('link') { <a [routerLink]="part.link">{{ part.text }}</a> }
            @case ('sep') { <span class="sep" aria-hidden="true">·</span> }
            @case ('archived') { <span class="archtag">{{ part.text }}</span> }
            @case ('typed') { <span class="typed">{{ part.text }}</span> }
            @default { <span>{{ part.text }}</span> }
          }
        }
      </p>
    </div>
    <span class="hent__who">
      <span class="sr-only">By </span>
      <span class="avatar avatar--sm" [class.avatar--sys]="v.who.kind === 'vitals'" [class.avatar--none]="v.who.kind === 'nobody'" aria-hidden="true">{{ v.who.initials }}</span>
      <span>
        @if (v.who.kind === 'nobody') {
          <span class="muted">{{ v.who.name }}</span>
        } @else {
          {{ v.who.name }}
        }
        @if (v.who.sub) {
          <small>{{ v.who.sub }}</small>
        }
      </span>
    </span>
    <span class="btn btn--icon btn--quiet hent__go" aria-hidden="true" (click)="toggled.emit()"><app-icon name="down" /></span>
    <div class="hent__det" [id]="id() + '-d'" [hidden]="!open()">
      @if (open()) {
        <app-save-detail [save]="v.save" [ctx]="ctx()" />
      }
    </div>
  `,
  styles: `
    :host {
      --row-bg: var(--c-raised);
      position: relative; display: grid; grid-template-columns: var(--tl-when) var(--tl-spine) minmax(0, 1fr) var(--tl-who) var(--control-h-sm);
      grid-template-areas: "when spine main who go" ". spine det det det"; column-gap: var(--s-3); padding: 0 var(--s-4); background: var(--row-bg);
      border-bottom: var(--line) solid var(--c-hairline);
    }
    :host(:last-child) { border-bottom: 0; }
    :host(:hover) { --row-bg: var(--c-row-hover); }
    :host(.is-open), :host(.is-open:hover) { --row-bg: var(--c-panel); }
    .hent__when { grid-area: when; padding: var(--s-3) 0; font: 400 var(--fs-mono-sm)/21px var(--f-mono); color: var(--c-steel); font-variant-numeric: tabular-nums; white-space: nowrap; }
    .hent__spine { grid-area: spine; position: relative; display: flex; justify-content: center; align-items: flex-start; padding-top: calc(var(--s-3) + (21px - var(--mk)) / 2); }
    .hent__spine::before { content: ""; position: absolute; left: 50%; top: 0; bottom: calc(-1 * var(--line)); margin-left: calc(var(--line) / -2); width: var(--line); background: var(--c-hairline-strong); }
    :host(:first-child) .hent__spine::before { top: calc(var(--s-3) + 10px); }
    :host(:last-child) .hent__spine::before { bottom: auto; height: calc(var(--s-3) + 10px); }
    :host(:only-child) .hent__spine::before { display: none; }
    .hent__spine app-mark { box-shadow: 0 0 0 var(--s-1) var(--row-bg); }
    .hent__main { grid-area: main; min-width: 0; padding: var(--s-3) 0; display: flex; flex-direction: column; gap: var(--s-0); }
    .hent__sum { align-self: flex-start; min-height: 24px; padding: 0; border: 0; background: none; text-align: left; color: var(--c-ink); font: 600 var(--fs-base)/1.4 var(--f-body); overflow-wrap: anywhere; }
    .hent__sum:hover { color: var(--c-link); text-decoration: underline; text-underline-offset: 2px; }
    .hent__sum .mono { font-size: var(--fs-mono); font-weight: 500; }
    .hent__meta { display: flex; flex-wrap: wrap; align-items: baseline; gap: var(--s-1) var(--s-2); font-size: var(--fs-sm); color: var(--c-steel); }
    .hent__meta .kind { font-size: var(--fs-2xs); }
    .hent__meta a { display: inline-flex; align-items: center; min-height: 24px; color: var(--c-ink); font-weight: 600; }
    .hent__meta a:hover { color: var(--c-link); }
    .sep { color: var(--c-hairline-strong); }
    .areatag, .archtag { display: inline-flex; align-items: center; padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); color: var(--c-ink); font: 700 var(--fs-3xs)/1.7 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; white-space: nowrap; background: var(--c-panel); }
    .archtag { background-image: repeating-linear-gradient(-45deg, var(--c-hairline) 0 var(--line), transparent var(--line) var(--s-1)); }
    .typed { font: 500 var(--fs-mono)/1.3 var(--f-mono); padding: 0 var(--s-1); border: var(--line) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-code-bg); color: var(--c-ink); }
    .hent__who { grid-area: who; display: flex; align-items: center; gap: var(--s-2); min-width: 0; padding: var(--s-3) 0; font-size: var(--fs-sm); line-height: 1.3; }
    .hent__who > span:last-child { min-width: 0; overflow-wrap: anywhere; }
    .hent__who small { display: block; font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); }
    .avatar--sm { width: var(--avatar-sm); height: var(--avatar-sm); font-size: var(--fs-2xs); flex: none; }
    .avatar--sys { background: var(--c-raised); color: var(--c-ink); border: var(--line) dashed var(--c-ink); }
    .avatar--none { background: transparent; color: var(--c-steel); border: var(--line) dashed var(--c-steel); }
    .hent__go { grid-area: go; align-self: start; margin-top: calc(var(--s-3) - var(--s-1)); color: var(--c-steel); cursor: pointer; }
    :host(.is-open) .hent__go { transform: rotate(180deg); }
    .hent__det { grid-area: det; min-width: 0; padding: 0 0 var(--s-4); }
    @media (max-width: 760px) {
      :host { grid-template-columns: var(--tl-spine) minmax(0, 1fr) var(--control-h-sm); grid-template-areas: "spine when go" "spine main go" "spine who who" "spine det det"; column-gap: var(--s-2); padding: 0 var(--s-3); }
      .hent__when { padding: var(--s-3) 0 0; line-height: 1.4; }
      .hent__main { padding: var(--s-1) 0 0; }
      .hent__who { padding: var(--s-1) 0 var(--s-3); font-size: var(--fs-xs); }
      .hent__who small { display: inline; margin-left: var(--s-1); }
    }
  `,
})
export class SaveEntry {
  readonly view = input.required<SaveView>();
  readonly ctx = input.required<SaveContext>();
  readonly open = input(false);

  /** Unique on the page: the entry's id, and its sentence's and detail's. */
  readonly id = input.required<string>();

  readonly toggled = output();
}
