import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';

const dateLine = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric', year: 'numeric' });

/**
 * Where the organization's name appears (the settings sample's side panel): small pictures of the sign-in page, the
 * dashboard's date line and a record's plate, each with the name marked as it is typed.
 */
@Component({
  selector: 'app-org-scenes',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="orgw" aria-labelledby="where-h">
      <div class="where__strip"><h2 id="where-h">Where the name appears</h2><span class="where__live" [class.is-dirty]="changed()">{{ changed() ? 'Not saved yet' : 'As saved' }}</span></div>
      <div class="scenes" aria-describedby="where-desc">
        <p class="sr-only" id="where-desc">Small pictures of three screens, each with the organization’s name marked.</p>
        <div class="scene">
          <div class="scene__k"><b>Sign-in page</b><span>/sign-in</span></div>
          <div class="scene__win sc-in" aria-hidden="true">
            <div class="sc-in__legend"><span>V</span><span>I</span><span>T</span><span>A</span><span>L</span><span>S</span></div>
            <div class="sc-in__side">
              @if (name()) {
                <p class="eyebrow"><mark class="orgmark">{{ name() }}</mark></p>
              }
              <h3>Sign in</h3>
              <span class="sc-bar"></span><span class="sc-bar"></span><span class="sc-bar sc-bar--go"></span>
            </div>
          </div>
        </div>
        <div class="scene">
          <div class="scene__k"><b>Dashboard</b><span>/dashboard</span></div>
          <div class="scene__win sc-dash" aria-hidden="true">
            <p class="eyebrow">{{ today() }}@if (name()) { · <mark class="orgmark">{{ name() }}</mark>}</p>
            <h3>Work queue</h3>
            <p>What needs attention across your systems, most urgent first.</p>
          </div>
        </div>
        <div class="scene">
          <div class="scene__k"><b>Every record’s plate</b><span>/systems/…</span></div>
          <div class="scene__win" aria-hidden="true">
            <div class="sc-plate">
              <div class="plate__strip"><span>VITALS · System record</span>@if (name()) {<span><mark class="orgmark">{{ name() }}</mark></span>}<span>Template v3</span></div>
              <div class="sc-plate__body"><span class="sc-plate__cls">A</span><span class="sc-plate__t"><b>A system</b><span>Its plate’s top strip carries the name.</span></span></div>
            </div>
          </div>
        </div>
      </div>
      <p class="where__foot"><app-icon name="info" size="xs" /><span>{{ foot() }}</span></p>
    </section>
  `,
  styles: `
    :host { --scene-legend: 64px; --scene-h: 132px; display: block; }
    .orgw { border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); overflow: hidden; background: var(--c-raised); box-shadow: var(--sh-1); }
    .where__strip { display: flex; justify-content: space-between; align-items: center; gap: var(--s-2) var(--s-4); flex-wrap: wrap; padding: var(--s-2) var(--s-4); background: var(--c-panel); border-bottom: var(--line) solid var(--c-hairline); }
    .where__strip h2 { font: 700 var(--fs-lg)/1.1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .where__live { display: inline-flex; align-items: center; gap: var(--s-1); font: 600 var(--fs-3xs)/1 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); }
    .where__live::before { content: ''; width: var(--lamp); height: var(--lamp); border-radius: var(--r-1); background: var(--c-go); }
    .where__live.is-dirty { color: var(--c-ink); }
    .where__live.is-dirty::before { background: var(--c-amber); }
    .scenes { display: flex; flex-direction: column; }
    .scene { display: grid; gap: var(--s-2); padding: var(--s-4); border-bottom: var(--line) solid var(--c-hairline); }
    .scene__k { display: flex; align-items: baseline; justify-content: space-between; gap: var(--s-2); flex-wrap: wrap; }
    .scene__k b { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .scene__k span { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); }
    .scene__win { border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-bg); overflow: hidden; }
    .orgmark { background: var(--c-mark-bg); color: var(--c-mark-ink); box-shadow: inset 0 calc(-1 * var(--line-2)) 0 var(--c-amber); padding: 0 var(--s-0); border-radius: var(--r-1); }
    .sc-in { display: grid; grid-template-columns: var(--scene-legend) minmax(0, 1fr); min-height: var(--scene-h); }
    .sc-in__legend { display: grid; grid-template-rows: repeat(6, minmax(0, 1fr)); background: var(--c-rail); color: var(--c-rail-ink-strong); border-right: var(--line-2) solid var(--c-amber); }
    .sc-in__legend span { display: grid; place-items: center; font: 700 var(--fs-md)/1 var(--f-label); border-bottom: var(--line) solid var(--c-rail-line); }
    .sc-in__side, .sc-dash { display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); padding: var(--s-3) var(--s-4); }
    .sc-in__side { background: var(--c-panel); }
    .eyebrow { font-size: var(--fs-3xs); }
    h3 { font: 700 var(--fs-xl)/1 var(--f-label); }
    .sc-bar { display: block; height: var(--s-4); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); }
    .sc-bar--go { background: var(--c-link); border-color: var(--c-link); width: 60%; }
    .sc-dash p:last-child { font-size: var(--fs-xs); color: var(--c-steel); }
    .sc-plate { margin: var(--s-3); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-raised); overflow: hidden; }
    .sc-plate .plate__strip { font-size: var(--fs-3xs); padding: var(--s-1) var(--s-3); gap: var(--s-1) var(--s-3); }
    .sc-plate__body { display: grid; grid-template-columns: var(--spine-w) minmax(0, 1fr); }
    .sc-plate__cls { display: grid; place-items: center; background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-2xl)/1 var(--f-label); border-right: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) 0; }
    .sc-plate__t { padding: var(--s-2) var(--s-3); display: flex; flex-direction: column; justify-content: center; }
    .sc-plate__t b { font: 700 var(--fs-xl)/1 var(--f-label); }
    .sc-plate__t span { font-size: var(--fs-xs); color: var(--c-steel); }
    .where__foot { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-2) var(--s-4); border-top: var(--line) solid var(--c-hairline); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (max-width: 520px) { .sc-in { grid-template-columns: var(--spine-w-sm) minmax(0, 1fr); } }
    @media (forced-colors: active) { .orgmark { forced-color-adjust: none; background: Highlight; color: HighlightText; } .where__live::before { forced-color-adjust: none; background: CanvasText; } }
  `,
})
export class OrgScenes {
  private readonly now = inject(CLOCK);

  /** The name as typed, trimmed. */
  readonly name = input.required<string>();
  /** It differs from the saved name. */
  readonly changed = input(false);

  protected readonly today = computed(() => dateLine.format(this.now()));
  protected readonly foot = computed(() =>
    !this.name()
      ? 'With no name, these places show nothing in its place: the sign-in page keeps only “Sign in”.'
      : this.changed()
        ? 'This is how it will read once you save. Everyone sees it straight away.'
        : 'Everyone sees the new name as soon as you save: no one needs to sign in again.',
  );
}
