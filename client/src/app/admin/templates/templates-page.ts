import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { type TemplateRegister, type TemplateRegisterItem, apiBase } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Icon } from '../../shared/icon';
import { loadFailure } from '../../shared/problems';
import { templateCode } from '../../shared/template-codes';
import { ArchiveTemplateDialog } from './archive-template-dialog';
import { NewTemplateDialog } from './new-template-dialog';
import { RevPair } from './rev-pair';
import { archivedWords, draftWords, publishedWords, versionTags } from './template-words';

/** One template, ready to show. */
interface Row {
  readonly item: TemplateRegisterItem;
  readonly code: string;
  readonly draft: number | null;
  readonly published: string;
  readonly draftBy: { readonly by: string; readonly when: string } | null;
  readonly archived: string | null;
  readonly versions: ReturnType<typeof versionTags>;
}

const GROUPS = [
  { kind: 'system', title: 'Systems', note: 'Each one appears in the Systems list' },
  { kind: 'component', title: 'Components', note: 'Each one is part of a system' },
] as const;

/**
 * Templates (`/admin/templates`, the admin screens spec 4.2 and the approved sample templates-list.html): the register
 * of templates, systems' first, then components', each opening from anywhere on its row, with its code on the dark spine (dashed while nothing is
 * published, hatched when archived), its name and description, its version as a revision pair with who published it
 * (and its draft, who saved it last), and how many records use each version, older versions in amber, each linking to
 * the template's Records view. Archived templates show behind a switch. New template asks for a name and a kind and opens
 * the new template's draft; Archive and Restore say what changes and what doesn't.
 */
@Component({
  selector: 'app-templates-page',
  imports: [ArchiveTemplateDialog, Icon, NewTemplateDialog, RevPair, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './templates-page.html',
  styleUrl: './templates-page.css',
})
export class TemplatesPage {
  private readonly auth = inject(AuthService);
  private readonly now = inject(CLOCK);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly showArchived = signal(false);
  protected readonly register = httpResource<TemplateRegister>(() => ({ url: `${apiBase}/templates/register`, params: { includeArchived: true } }));
  protected readonly failure = computed(() => (this.register.error() ? loadFailure(this.register.error()) : null));

  /** The dialog open now: New template, or Archive or Restore of a template. */
  protected readonly creating = signal(false);
  protected readonly archiving = signal<TemplateRegisterItem | null>(null);

  protected readonly rows = computed<Row[]>(() => {
    const me = this.auth.user()?.displayName;
    const now = this.now();
    return (this.register.hasValue() ? this.register.value().items : []).map((item) => ({
      item,
      code: templateCode(item.id, item.name),
      draft: item.draft ? item.draft.baseVersion + 1 : null,
      published: publishedWords(item, me, now),
      draftBy: item.draft ? draftWords(item.draft, me, now) : null,
      archived: item.isArchived ? archivedWords(item, me, now) : null,
      versions: versionTags(item),
    }));
  });

  protected readonly groups = computed(() =>
    GROUPS.map((group) => ({ ...group, rows: this.rows().filter((row) => row.item.appliesTo === group.kind && (this.showArchived() || !row.item.isArchived)) })).filter(
      (group) => group.rows.length > 0,
    ),
  );

  protected readonly active = computed(() => (this.register.hasValue() ? this.register.value().active : 0));
  protected readonly archived = computed(() => (this.register.hasValue() ? this.register.value().archived : 0));
  protected readonly drafts = computed(() => this.rows().filter((row) => row.draft !== null && !row.item.isArchived).length);

  /** After New template: the new template's draft. */
  protected created(id: string): void {
    this.creating.set(false);
    void this.router.navigate(['/admin/templates', id]);
  }

  /** After Archive or Restore: the register again (an archived template shown where it is), the focus on the title. */
  protected changed(archived: boolean): void {
    this.archiving.set(null);
    if (archived) {
      this.showArchived.set(true);
    }

    this.register.reload();
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#t-title')?.focus(), { injector: this.injector });
  }
}
