import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { timeOf } from '../admin-words';
import { type PlacedProblem, problemWhere } from './draft-model';
import { DraftStore } from './draft-store';
import { archivedWords } from './template-words';

/**
 * The notices above the editor (the editor sample's): someone else saved the draft since it was read (nothing was
 * saved, Reload the draft), the draft was published or discarded meanwhile, the template is archived, and, when asked
 * for, the problems to fix before publishing, each linking to its place.
 */
@Component({
  selector: 'app-draft-notices',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let e = store.editor()!;
    @switch (store.state()) {
      @case ('conflict') {
        <div class="notice notice--err" tabindex="-1" id="conflict-n">
          <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not saved</span></div>
          <div class="notice__txt">
            <h2>{{ theirsHeading() }}</h2>
            <p>Your latest changes weren’t saved, so neither of you overwrote the other. Reload the draft to see what {{ theirsFirst() }} changed, then make yours again.</p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="reload.emit()"><app-icon name="retry" size="xs" />Reload the draft</button></div>
        </div>
      }
      @case ('gone') {
        <div class="notice notice--err" tabindex="-1" id="conflict-n">
          <div class="notice__k"><span class="notice__slot notice__slot--line" aria-hidden="true"><app-icon name="history" /></span><span class="notice__small">Not saved</span></div>
          <div class="notice__txt">
            <h2>Your latest changes weren’t saved</h2>
            <p>{{ store.failure() }}</p>
          </div>
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="reload.emit()"><app-icon name="retry" size="xs" />Reload the template</button></div>
        </div>
      }
    }
    @if (e.template.isArchived) {
      <div class="notice notice--warn">
        <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="archive" /></span><span class="notice__small">Archived</span></div>
        <div class="notice__txt">
          <h2>{{ archived() }}</h2>
          <p>It isn’t offered for new records, and it can’t be changed until it’s restored. Records that use it keep working.</p>
        </div>
        <div class="notice__act"><a class="btn btn--sm" routerLink="/admin/templates"><app-icon name="retry" size="xs" />Restore it on Templates</a></div>
      </div>
    }
    @if (showProblems() && problems().length > 0) {
      <div class="notice notice--err" tabindex="-1" id="problems-n">
        <div class="notice__k"><span class="notice__big">{{ problems().length }}</span><span class="notice__small">To fix</span></div>
        <div class="notice__txt">
          <h2>{{ problems().length }} {{ problems().length === 1 ? 'problem' : 'problems' }} to fix before you can publish</h2>
          <p>The draft is saved as it is, problems and all, so you can come back to it.</p>
          <ul class="plist plist--err">
            @for (p of problems(); track $index) {
              <li><a href="#" (click)="$event.preventDefault(); go.emit(p)">{{ where(p) }}</a><span class="msg">{{ p.message }}</span></li>
            }
          </ul>
        </div>
      </div>
    }
  `,
  styles: `:host { display: flex; flex-direction: column; gap: var(--s-3); } :host:empty { display: none; } .notice__slot--line { border-color: currentColor; background: transparent; color: inherit; }`,
})
export class DraftNotices {
  protected readonly store = inject(DraftStore);
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);

  /** The problems notice shows (after "N problems to fix", or Review and publish with problems). */
  readonly showProblems = input(false);

  readonly reload = output();
  readonly go = output<PlacedProblem>();

  /** The problems still about something in the draft. */
  protected readonly problems = computed(() => this.store.problems().filter((p) => p.section === null || this.store.model().sections.some((s) => s.key === p.section)));
  protected readonly archived = computed(() => archivedWords(this.store.editor()!.template, this.auth.user()?.displayName, this.now()));

  protected readonly theirsHeading = computed(() => {
    const draft = this.store.theirs()?.draft;
    return draft ? `${draft.updatedBy} changed this draft at ${timeOf(new Date(draft.updatedAt))}` : 'Someone else changed this draft';
  });

  protected readonly theirsFirst = computed(() => this.store.theirs()?.draft?.updatedBy.split(' ')[0] ?? 'they');

  protected where(problem: PlacedProblem): string {
    return problemWhere(problem, this.store.model());
  }
}
