import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../../shared/icon';
import { revisionWords } from './template-words';

/**
 * The revision pair (the 6b samples' one new shape): a published version is a solid block; the draft, the next version,
 * is the same block drawn as an empty dashed slot, there but not real yet. Nothing published is a dashed "–". With
 * captions it is the editor's head ("Published", "Draft", "None yet"); `filled` plays the draft filling in (publishing).
 */
@Component({
  selector: 'app-rev-pair',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="rev" [class.rev--sm]="size() === 'sm'" [class.rev--caps]="captions()" role="img" [attr.aria-label]="said()">
      @if (!draftOnly()) {
        @if (current() > 0) {
          <span class="rev__v" [class.is-filled]="filled()"><small>v</small>{{ current() }}</span>
        } @else {
          <span class="rev__v rev__v--none">–</span>
        }
      }
      @if (draft(); as draft) {
        @if (!draftOnly()) {
          <app-icon name="arrow" />
        }
        <span class="rev__v rev__v--draft"><small>v</small>{{ draft }}</span>
      }
      @if (captions()) {
        <span class="rev__k">{{ current() > 0 ? (draft() ? 'Published' : 'Published · no draft') : 'None yet' }}</span>
        @if (draft()) {
          <span class="rev__k rev__k--draft">Draft</span>
        }
      }
    </span>
  `,
  styles: `
    :host { display: inline-flex; flex: none; --rev-h: 44px; --rev-h-sm: 30px; }
    .rev { display: inline-flex; align-items: center; gap: var(--s-1); vertical-align: middle; }
    .rev > .ico { color: var(--c-steel); }
    .rev__v { display: inline-flex; align-items: baseline; justify-content: center; gap: var(--s-0); min-width: var(--rev-h); height: var(--rev-h); padding: var(--s-1) var(--s-2) 0; border: var(--line-2) solid var(--c-block); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-2xl)/1 var(--f-label); font-variant-numeric: tabular-nums; }
    .rev__v small { font-size: var(--fs-sm); color: var(--c-on-block-dim); }
    .rev__v--draft { background: var(--c-raised); color: var(--c-ink); border-style: dashed; border-color: var(--c-amber-line); }
    .rev__v--draft small { color: var(--c-steel); }
    .rev__v--none { background: transparent; color: var(--c-steel); border-style: dashed; border-color: var(--c-hairline-strong); }
    .rev--sm .rev__v { min-width: var(--rev-h-sm); height: var(--rev-h-sm); padding: var(--s-1) var(--s-1) 0; font-size: var(--fs-lg); }
    .rev--sm .rev__v small { font-size: var(--fs-2xs); }
    .rev--sm > .ico { width: var(--icon-xs); height: var(--icon-xs); }
    .rev--caps { display: inline-grid; grid-template-columns: auto auto auto; gap: var(--s-1); justify-items: center; }
    .rev__k { grid-column: 1; font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-steel); white-space: nowrap; }
    .rev__k--draft { grid-column: 3; }
    .rev--caps:not(:has(.rev__v--draft)) { grid-template-columns: auto; }
    .rev__v.is-filled { animation: fillin 900ms var(--ease) both; }
    @keyframes fillin {
      0%, 60% { background: var(--c-raised); color: var(--c-ink); border-style: dashed; border-color: var(--c-amber-line); }
      100% { background: var(--c-block); color: var(--c-on-block); border-style: solid; border-color: var(--c-block); }
    }
    @media (prefers-reduced-motion: reduce) { .rev__v.is-filled { animation: none; } }
  `,
})
export class RevPair {
  /** The current version; 0 when nothing is published. */
  readonly current = input.required<number>();
  /** The draft's version, or null when there is no draft. */
  readonly draft = input<number | null>(null);
  readonly size = input<'sm' | 'lg'>('lg');
  readonly captions = input(false);
  readonly filled = input(false);
  /** Only the draft's slot (the save bar's). */
  readonly draftOnly = input(false);

  protected readonly said = computed(() => (this.draftOnly() ? `Draft of version ${this.draft()}` : revisionWords(this.current(), this.draft())));
}
