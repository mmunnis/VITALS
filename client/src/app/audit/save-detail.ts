import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { AuditSave } from '../api/types';
import { LookupsService } from '../shared/lookups.service';
import { Ledger } from './ledger';
import { SaveFacts } from './save-facts';
import { detailOf } from './save-detail-model';
import type { SaveContext } from './save-view';

/**
 * An opened save (the audit history spec, 3.1): when it was saved and what it covers, a link to what it changed while
 * it exists, and then the ledger of its fields, a sentence for an action, or a few facts.
 */
@Component({
  selector: 'app-save-detail',
  imports: [Ledger, RouterLink, SaveFacts],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let d = detail();
    <p class="hdet__head">
      @for (bit of d.head; track $index) {
        @if (!$first) {
          <span class="sep" aria-hidden="true">·</span>
        }
        <span>{{ bit }}</span>
      }
      @if (d.end; as end) {
        <span class="hdet__end"><a [routerLink]="end.link">{{ end.text }}</a></span>
      }
    </p>
    @for (block of d.blocks; track $index) {
      @switch (block.kind) {
        @case ('ledger') {
          <app-ledger [rows]="block.rows" [created]="block.created" [caption]="block.caption" [log]="ctx().mode === 'log'" />
        }
        @case ('facts') {
          <app-save-facts [facts]="block.facts" />
        }
        @case ('say') {
          <div class="hsay">
            @for (line of block.lines; track $index) {
              <p>
                @for (part of line; track $index) {
                  @if (part.link) {
                    <a [routerLink]="part.link">{{ part.text }}</a>
                  } @else if (part.bold) {
                    <b>{{ part.text }}</b>
                  } @else if (part.mono) {
                    <span class="mono">{{ part.text }}</span>
                  } @else {
                    {{ part.text }}
                  }
                }
              </p>
            }
            @if (block.note) {
              <p class="rlog__note">{{ block.note }}</p>
            }
          </div>
        }
        @case ('help') {
          <p class="help">{{ block.text }}</p>
        }
      }
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .hdet__head { display: flex; flex-wrap: wrap; align-items: baseline; gap: var(--s-1) var(--s-2); font-size: var(--fs-xs); color: var(--c-steel); }
    .sep { color: var(--c-hairline-strong); }
    .hdet__head a { font-weight: 600; }
    .hdet__end { margin-left: auto; }
    .hsay { display: flex; flex-direction: column; gap: var(--s-2); max-width: var(--prose-w); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised); font-size: var(--fs-md); }
    .hsay a { font-weight: 600; }
    .rlog__note { margin: 0; color: var(--c-ink); }
    .rlog__note::before { content: "“"; color: var(--c-steel); }
    .rlog__note::after { content: "”"; color: var(--c-steel); }
    .hsay .mono { font-size: var(--fs-mono); }
    @media (max-width: 520px) { .hdet__end { margin-left: 0; flex-basis: 100%; } }
    @media (forced-colors: active) { .hsay { border: var(--line-2) solid CanvasText; } }
  `,
})
export class SaveDetail {
  private readonly lookups = inject(LookupsService);

  readonly save = input.required<AuditSave>();
  readonly ctx = input.required<SaveContext>();

  protected readonly detail = computed(() =>
    detailOf(this.save(), this.ctx(), (category, code) => this.lookups.label(category as Parameters<LookupsService['label']>[0], code)),
  );
}
