import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { type DraftChange, changesSince } from './draft-model';
import { DraftStore } from './draft-store';
import { RevPair } from './rev-pair';
import { draftWords } from './template-words';

/**
 * The editor's save bar, which holds the draft's state (the editor sample's): the draft's slot, whether it is saved
 * (it saves itself), saving, or not saved and why; how many changes it makes since the version it started from (a list
 * that opens), how many problems keep it from being published, Discard draft and Review and publish. With no draft it
 * offers Edit template, which starts one.
 */
@Component({
  selector: 'app-draft-bar',
  imports: [Icon, RevPair],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = store.editor()!;
    <div class="savebar draftbar" role="region" aria-label="Draft">
      <div class="savebar__status">
        <span class="sr-only" role="status">{{ spoken() }}</span>
        @if (e.template.isArchived) {
          <span class="draftst"><span class="draftst__t">Archived: restore it on the Templates page to change it.</span></span>
        } @else if (e.draft; as draft) {
          <span class="draftst">
            <app-rev-pair [current]="draft.baseVersion" [draft]="draft.baseVersion + 1" size="sm" [draftOnly]="true" />
            @switch (store.state()) {
              @case ('saving') {
                <span class="saving"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving the draft…</span>
              }
              @case ('pending') {
                <span class="saving"><span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving the draft…</span>
              }
              @case ('failed') {
                <span class="notsaved">Not saved</span><span class="draftst__t">{{ store.failure() }}</span>
                <button class="btn btn--sm" type="button" (click)="store.retry()"><app-icon name="retry" size="xs" />Try again</button>
              }
              @case ('conflict') {
                <span class="notsaved">Not saved</span><span class="draftst__t">{{ theirs() }}</span>
              }
              @case ('gone') {
                <span class="notsaved">Not saved</span><span class="draftst__t">{{ store.failure() }}</span>
              }
              @default {
                <span class="draftst__t"><b>Draft</b> · {{ saved() }} · {{ draft.baseVersion === 0 ? 'new template' : 'started from v' + draft.baseVersion }}</span>
              }
            }
          </span>
          @if (changes().length > 0) {
            <button class="dirtychip" type="button" aria-controls="draft-changes" [attr.aria-expanded]="open()" (click)="open.set(!open())">
              {{ changes().length }} {{ changes().length === 1 ? 'change' : 'changes' }} since v{{ draft.baseVersion }}<app-icon name="down" size="xs" />
            </button>
          }
          @if (problems() > 0) {
            <button class="linkbtn errcount" type="button" (click)="showProblems.emit()"><app-icon name="alert" size="xs" />{{ problems() }} {{ problems() === 1 ? 'problem' : 'problems' }} to fix</button>
          }
          @if (changes().length > 0) {
            <ul class="changes" id="draft-changes" aria-label="Changes in this draft" [hidden]="!open()">
              @for (change of changes(); track $index) {
                <li><span><span class="chgpath">{{ change.where }}</span> {{ change.what }}</span></li>
              }
            </ul>
          }
        } @else if (store.failure(); as failure) {
          <span class="draftst"><span class="notsaved">No draft started</span><span class="draftst__t">{{ failure }}</span></span>
        } @else {
          <span class="draftst"><span class="draftst__t">Version {{ e.template.currentVersion }} is published. Changes go into a draft that only Administrators see.</span></span>
        }
      </div>
      <div class="actions">
        @if (!e.template.isArchived) {
          @if (e.draft) {
            <button class="btn btn--danger" type="button" (click)="discard.emit()"><app-icon name="trash" />Discard draft</button>
            <button class="btn btn--primary" type="button" (click)="review.emit()"><app-icon name="check" />{{ e.draft.baseVersion === 0 ? 'Review and publish v1' : 'Review and publish' }}</button>
          } @else {
            <button class="btn btn--primary" type="button" [attr.aria-disabled]="starting() ? 'true' : null" (click)="edit.emit()"><app-icon name="edit" />{{ starting() ? 'Starting a draft…' : 'Edit template' }}</button>
          }
        }
      </div>
    </div>
  `,
  styles: `
    :host { display: block; position: sticky; bottom: var(--s-4); z-index: 2; }
    .draftst { display: inline-flex; align-items: center; gap: var(--s-2) var(--s-3); flex-wrap: wrap; }
    .draftst__t { color: var(--c-steel); }
    .draftst__t b { color: var(--c-ink); font-weight: 600; }
    .saving { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-ink); font-weight: 600; }
    .notsaved { display: inline-flex; align-items: center; gap: var(--s-2); color: var(--c-red); font-weight: 600; }
    .notsaved::before { content: ''; width: var(--s-3); height: var(--s-3); flex: none; background: var(--c-red); border: var(--line) solid var(--c-red); }
    .savebar__status { flex: 1 1 360px; }
    @media (max-width: 520px) { .actions .btn { flex: 1 1 auto; } }
    @media (forced-colors: active) { .notsaved::before { forced-color-adjust: none; background: CanvasText; border-color: CanvasText; } }
  `,
})
export class DraftBar {
  protected readonly store = inject(DraftStore);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);

  /** A draft is being started (Edit template). */
  readonly starting = input(false);

  readonly discard = output();
  readonly review = output();
  readonly showProblems = output();
  readonly edit = output();

  protected readonly open = signal(false);
  protected readonly changes = computed<DraftChange[]>(() => changesSince(this.store.model(), this.store.editor()?.base ?? null));
  protected readonly problems = computed(() => this.store.problems().length);
  protected readonly saved = computed(() => {
    const draft = this.store.editor()?.draft;
    return draft ? draftWords(draft, this.auth.user()?.displayName, this.now()).when : '';
  });

  /** What the screen reader hears when a save doesn't go through (the bar's other changes aren't spoken). */
  protected readonly spoken = computed(() => {
    switch (this.store.state()) {
      case 'failed':
      case 'gone':
        return `The draft wasn’t saved. ${this.store.failure() ?? ''}`.trim();
      case 'conflict':
        return `The draft wasn’t saved. ${this.theirs()}`.trim();
      default:
        return '';
    }
  });

  /** "Sam Whitaker changed the draft at 14:36". */
  protected readonly theirs = computed(() => {
    const draft = this.store.theirs()?.draft;
    return draft ? `${draft.updatedBy} changed the draft, ${draftWords(draft, undefined, this.now()).when.replace('saved ', '')}` : (this.store.failure() ?? '');
  });
}
