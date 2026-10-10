import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { prepareRichText } from '../fields/rich-text';
import { CopyButton } from '../shared/copy-button';
import { Icon } from '../shared/icon';
import { ToastService } from '../shared/toast.service';
import { textOfHtml } from './save-detail-model';
import { diffWords, markHtml } from './word-diff';

/**
 * Long text and rich text (the audit history spec, 3.1): one view with the words added and removed marked, and a switch
 * to show the old and new text in full, side by side, each with Copy. Rich text keeps its paragraphs, lists and links.
 */
@Component({
  selector: 'app-value-diff',
  imports: [CopyButton, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (full()) {
      <div class="rdiff__cols">
        <div class="rdiff__col rdiff__col--old">
          <header><span class="label">Before</span><app-copy-button [value]="beforeText()" [label]="label() + ' before'" /></header>
          @if (html()) {
            <div class="rdiff__body rte" [innerHTML]="beforeHtml()"></div>
          } @else {
            <div class="rdiff__body">{{ before() }}</div>
          }
        </div>
        <div class="rdiff__col">
          <header><span class="label">After</span><app-copy-button [value]="afterText()" [label]="label() + ' after'" /></header>
          @if (html()) {
            <div class="rdiff__body rte" [innerHTML]="afterHtml()"></div>
          } @else {
            <div class="rdiff__body">{{ after() }}</div>
          }
        </div>
      </div>
    } @else if (html()) {
      <div class="rdiff__body wd rte" [innerHTML]="marked()"></div>
    } @else {
      <!-- On one line: spaces between the pieces would read as spaces in the text. -->
      <div class="rdiff__body wd"><span>@for (piece of pieces(); track $index) {@switch (piece.kind) {@case ('del') {<del>{{ piece.text }}</del>}@case ('add') {<ins>{{ piece.text }}</ins>}@default {<span>{{ piece.text }}</span>}}}</span></div>
    }
    <div class="rdiff__bar">
      <button class="switch" type="button" role="switch" [attr.aria-checked]="full()" (click)="full.set(!full())"><span class="switch__track" aria-hidden="true"></span>Show old and new in full</button>
      @if (!full()) {
        <span class="dkey"><span><ins class="wd">Added</ins></span><span><del class="wd">Removed</del></span></span>
      }
      <span class="actions">
        <button class="btn btn--sm btn--quiet" type="button" (click)="copy(beforeText(), 'before')"><app-icon name="copy" size="xs" />Copy before</button>
        <button class="btn btn--sm btn--quiet" type="button" (click)="copy(afterText(), 'after')"><app-icon name="copy" size="xs" />Copy after</button>
      </span>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-3); }
    .rdiff__body { display: flex; flex-direction: column; gap: var(--s-2); max-width: var(--prose-w); font-size: var(--fs-base); line-height: 1.65; white-space: pre-line; }
    .rdiff__body.rte { white-space: normal; }
    .wd ins, ins.wd, .wd ::ng-deep ins { text-decoration: underline var(--line-2) var(--c-go); text-underline-offset: 3px; background: var(--c-go-soft); color: var(--c-ink); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .wd del, del.wd, .wd ::ng-deep del { text-decoration: line-through var(--line-2) var(--c-red); background: var(--c-red-soft); color: var(--c-ink); border-radius: var(--r-1); padding: 0 var(--s-0); }
    .rdiff__bar { display: flex; flex-wrap: wrap; align-items: center; gap: var(--s-2) var(--s-4); padding-top: var(--s-2); border-top: var(--line) dashed var(--c-hairline-strong); }
    .rdiff__bar .switch { height: var(--control-h-sm); font-size: var(--fs-sm); }
    .rdiff__bar .actions { margin-left: auto; gap: var(--s-1); }
    .dkey { display: inline-flex; flex-wrap: wrap; gap: var(--s-2) var(--s-3); font-size: var(--fs-xs); color: var(--c-steel); }
    .rdiff__cols { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--s-3); }
    .rdiff__col { display: flex; flex-direction: column; gap: var(--s-2); min-width: 0; padding: var(--s-3); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-panel); }
    .rdiff__col header { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); }
    .rdiff__col .rdiff__body { font-size: var(--fs-md); }
    .rdiff__col--old .rdiff__body { color: var(--c-steel); }
    @media (max-width: 760px) { .rdiff__cols { grid-template-columns: minmax(0, 1fr); } .rdiff__bar .actions { margin-left: 0; width: 100%; } }
    @media (forced-colors: active) { .wd ins, ins.wd, .wd del, del.wd { text-decoration-color: CanvasText; } }
  `,
})
export class ValueDiff {
  private readonly document = inject(DOCUMENT);
  private readonly toasts = inject(ToastService);

  readonly before = input.required<string>();
  readonly after = input.required<string>();

  /** Rich text (HTML, as the server sanitized it) rather than plain long text. */
  readonly html = input(false);

  /** The field's label, for the copy buttons' names. */
  readonly label = input('the text');

  protected readonly full = signal(false);
  protected readonly pieces = computed(() => diffWords(this.before(), this.after()));
  protected readonly beforeHtml = computed(() => prepareRichText(this.before(), this.document));
  protected readonly afterHtml = computed(() => prepareRichText(this.after(), this.document));

  /** Marked after each side is prepared, so the marks aren't taken for tags rich text doesn't allow. */
  protected readonly marked = computed(() => markHtml(this.beforeHtml(), this.afterHtml()));
  protected readonly beforeText = computed(() => (this.html() ? textOfHtml(this.before()) : this.before()));
  protected readonly afterText = computed(() => (this.html() ? textOfHtml(this.after()) : this.after()));

  protected async copy(text: string, side: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      this.toasts.show(`Copied ${this.label()} ${side}.`);
    } catch {
      this.toasts.show('Couldn’t copy. Select the text and copy it instead.');
    }
  }
}
