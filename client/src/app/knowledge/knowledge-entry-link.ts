import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { apiBase, type KnowledgeEntry } from '../api/types';
import { entryAnchor } from '../records/knowledge-entries';
import { Icon } from '../shared/icon';
import { isNotFound, loadFailure } from '../shared/problems';

/**
 * /knowledge/:id, the address of a knowledge entry (the one to put in a ticket): it opens the entry on its record's
 * page, scrolled to it and expanded, in place of this address in the history.
 */
@Component({
  selector: 'app-knowledge-entry-link',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="screen" aria-labelledby="entry-title">
      @if (notFound()) {
        <div class="reg">
          <div class="regmsg">
            <span class="kbslot" aria-hidden="true"><span>KB</span><span>????</span></span>
            <div class="regmsg__body">
              <h1 class="page-title" id="entry-title" tabindex="-1" data-focus>This knowledge entry doesn’t exist or was deleted</h1>
              <p>Find it by number or title in the Knowledge list.</p>
              <div class="actions"><a class="btn btn--primary" routerLink="/knowledge"><app-icon name="book" />Go to Knowledge</a></div>
            </div>
          </div>
        </div>
      } @else if (failure(); as failure) {
        <div class="reg">
          <div class="regmsg">
            <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
            <div class="regmsg__body" role="alert">
              <h1 class="page-title" id="entry-title" tabindex="-1" data-focus>The knowledge entry didn’t load</h1>
              <p>{{ failure }}</p>
              <div class="actions"><button class="btn" type="button" (click)="entry.reload()"><app-icon name="retry" />Try again</button></div>
            </div>
          </div>
        </div>
      } @else {
        <h1 class="sr-only" id="entry-title" tabindex="-1" data-focus>Opening the knowledge entry</h1>
        <p class="muted" role="status">Opening the knowledge entry…</p>
      }
    </section>
  `,
})
export class KnowledgeEntryLink {
  private readonly router = inject(Router);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly entry = httpResource<KnowledgeEntry>(() => `${apiBase}/knowledge-entries/${encodeURIComponent(this.id())}`);
  protected readonly notFound = computed(() => isNotFound(this.entry.error()));
  protected readonly failure = computed(() => (this.entry.error() && !this.notFound() ? loadFailure(this.entry.error()) : null));

  constructor() {
    effect(() => {
      if (this.entry.hasValue()) {
        const entry = this.entry.value();
        void this.router.navigate([entry.recordKind === 'system' ? '/systems' : '/components', entry.recordId], {
          fragment: entryAnchor(entry),
          replaceUrl: true,
        });
      }
    });
  }
}
