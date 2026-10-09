import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { TemplateRegisterItem } from '../../api/types';
import { Icon } from '../../shared/icon';
import type { PublishedVersion } from './publish-page';
import { unitOf } from './template-words';

/**
 * The notice a template's page shows after a publish (the publish sample's last state): the draft's slot filled in, the
 * version published, and what that means for the records on older versions listed below. With no draft left, it offers
 * to start a new one.
 */
@Component({
  selector: 'app-published-notice',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="notice notice--go" tabindex="-1" id="published-n">
      <div class="notice__k">
        <span class="notice__rev" aria-hidden="true"><span class="old">{{ published().from || '–' }}</span><app-icon name="arrow" /><span class="notice__big new is-filled">{{ published().to }}</span></span>
        <span class="notice__small">Published</span>
      </div>
      <div class="notice__txt">
        <h2>Version {{ published().to }} of {{ template().name }} is published</h2>
        <p>{{ said() }}</p>
      </div>
      @if (canStart()) {
        <div class="notice__act"><button class="btn btn--sm" type="button" (click)="start.emit()"><app-icon name="edit" size="xs" />Start a new draft</button></div>
      }
    </div>
  `,
  styles: `
    :host { display: block; }
    .notice__rev .new { display: inline-grid; place-items: center; min-width: var(--s-7); padding: var(--s-1) var(--s-1) 0; border: var(--line-2) solid currentColor; border-radius: var(--r-1); background: var(--c-on-go); color: var(--c-go); }
    .notice__rev .new.is-filled { animation: fillgo 900ms var(--ease) both; }
    @keyframes fillgo {
      0%, 55% { background: transparent; color: var(--c-on-go); border-style: dashed; }
      100% { background: var(--c-on-go); color: var(--c-go); border-style: solid; }
    }
    @media (prefers-reduced-motion: reduce) { .notice__rev .new.is-filled { animation: none; } }
  `,
})
export class PublishedNotice {
  readonly published = input.required<PublishedVersion>();
  readonly template = input.required<TemplateRegisterItem>();
  /** The template has no draft now, so a new one can be started. */
  readonly canStart = input(true);

  readonly start = output();

  /** "New Vended Systems start from it. The 7 systems below are on older versions; …". */
  protected readonly said = computed(() => {
    const t = this.template();
    const [one, many] = unitOf(t.appliesTo);
    if (this.published().from === 0) {
      return `People can choose it for new ${many} from now on.`;
    }

    const older = t.records.filter((r) => r.version < t.currentVersion).reduce((sum, r) => sum + r.records, 0);
    if (older === 0) {
      return `New ${t.name}s start from it. No ${one} is on an older version.`;
    }

    return `New ${t.name}s start from it. The ${older === 1 ? one : `${older} ${many}`} below ${older === 1 ? 'is on an older version; it shows' : 'are on older versions; each shows'} “Review template update” until its editor accepts it. Nothing on them has changed yet.`;
  });
}
