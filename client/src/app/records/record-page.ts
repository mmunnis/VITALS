import { DOCUMENT } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, afterRenderEffect, computed, effect, forwardRef, inject, input, linkedSignal, resource, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter, map } from 'rxjs';
import { type AddedReview, apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordReminders, type RecordResponse, type Reminder, type TemplateVersion } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { RecordContext } from '../fields/record-context';
import { member } from '../fields/values';
import { AcknowledgeDialog } from '../reminders/acknowledge-dialog';
import { RecordRemindersSection } from '../reminders/record-reminders';
import { kindLabel, plateTag, quietUntil } from '../reminders/reminder-view';
import { formatDay, formatMoment, formatShortDay, isoDay } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon, type IconName } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { isNotFound, loadFailure } from '../shared/problems';
import { SEEDED_TEMPLATES } from '../shared/template-codes';
import { TemplatesService } from '../shared/templates.service';
import { ToastService } from '../shared/toast.service';
import { ArchiveDialog } from './archive-dialog';
import { DatabaseRack, type RackDatabase } from './database-rack';
import { ExportDialog } from './export-dialog';
import { connectTo, dependents, inBatches, instanceText, isDatabase, isDatabaseServer, needingSystems, stepsIn } from './databases';
import { CreateDialog } from './create-dialog';
import { KnowledgeDialog } from './knowledge-dialog';
import { KnowledgeEntries, entryAnchor } from './knowledge-entries';
import { OnCall } from './on-call';
import { AddLinkDialog } from './add-link-dialog';
import { AttachmentsPanel } from './attachments/attachments-panel';
import { DeleteFileDialog } from './attachments/delete-file-dialog';
import { ComponentsTable, LinksList } from './record-panels';
import { type PlateFact, RecordPlate } from './record-plate';
import { readingLayout } from './record-layout';
import { RecordSection } from './record-section';
import { RecordHistory } from '../history/record-history';
import { RecordViews } from '../history/record-views';
import { RecordsService } from './records.service';
import { RemoveLinkDialog } from './remove-link-dialog';
import { ReviewDialog } from './review-dialog';
import { templateChanges } from './template-diff';
import { type UpgradeOutcome, countWord } from './template-update-page';

export type RecordKind = 'system' | 'component';

const NO_NOTES: Readonly<Record<string, string>> = {};

/** What the page says when it was opened from a reminder email's Acknowledge link. */
interface LinkNotice {
  readonly tone: 'new' | 'go';
  readonly icon: IconName;
  readonly small: string;
  readonly title: string;
  readonly text: string;
  readonly seeIt: boolean;
}

/** An entry in the section outline. */
interface OutlineItem {
  readonly id: string;
  readonly label: string;
  readonly count: number;
}

/**
 * A system's page (/systems/:id) or a component's (/components/:id): the sample's record page and the approved
 * component sample. The data plate, the section outline with #section anchors, every section and field of the template
 * and the record shown by type (empty ones set aside), then components, links, attachments and knowledge entries. An
 * address ending in #kb-0031 opens that entry and scrolls to it. The field displays share the record's id and
 * attachments through RecordContext. The template's sections are `sec-<key>`; the page's own are `sec-panel-…`, which
 * no section key can produce (keys have no hyphen). Last come the record's reminders (sub-project 5b), with the plate's
 * reminder tag; an email's Acknowledge link (`?acknowledge=<reminder>`) opens the Acknowledge dialog for an Editor, after
 * sign-in as any page, or says why it can't (already acknowledged, closed, a Reader).
 */
@Component({
  selector: 'app-record-page',
  imports: [
    AcknowledgeDialog,
    AddLinkDialog,
    ArchiveDialog,
    AttachmentsPanel,
    ComponentsTable,
    CreateDialog,
    DatabaseRack,
    DeleteFileDialog,
    ExportDialog,
    Icon,
    KnowledgeDialog,
    KnowledgeEntries,
    LinksList,
    OnCall,
    RecordHistory,
    RecordPlate,
    RecordRemindersSection,
    RecordViews,
    RecordSection,
    RemoveLinkDialog,
    ReviewDialog,
    RouterLink,
  ],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './record-page.html',
})
export class RecordPage implements RecordContext {
  private readonly document = inject(DOCUMENT);
  private readonly title = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  private readonly acknowledgeLink = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map((params) => params.get('acknowledge'))));
  private readonly ackDialog = viewChild(AcknowledgeDialog);
  protected readonly lookups = inject(LookupsService);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly knowledge = viewChild(KnowledgeEntries);
  private readonly auth = inject(AuthService);
  private readonly toasts = inject(ToastService);
  private readonly injector = inject(Injector);
  private readonly templates = inject(TemplatesService);
  private readonly recordsService = inject(RecordsService);
  private readonly router = inject(Router);

  /** From the route: the record's id, and whether it is a system or a component. */
  readonly id = input.required<string>();
  readonly kind = input.required<RecordKind>();

  /** Which view under the plate: the record, or its history (sub-project 7, choice 1). */
  readonly view = input<'record' | 'history'>('record');

  protected readonly record = httpResource<RecordResponse>(() => `${apiBase}/${this.kind() === 'system' ? 'systems' : 'components'}/${encodeURIComponent(this.id())}`);

  /** A component's system: its class, and its owner and contacts when the component has none. */
  protected readonly system = httpResource<RecordResponse>(() => {
    const record = this.record.hasValue() ? this.record.value() : undefined;
    return record?.kind === 'component' && record.systemId ? `${apiBase}/systems/${record.systemId}` : undefined;
  });

  protected readonly entries = httpResource<KnowledgeEntry[]>(() => ({
    url: `${apiBase}/records/${encodeURIComponent(this.id())}/knowledge-entries`,
    params: { includeComponents: true },
  }));

  /**
   * The record's links; a system's come with its components' (one read serves a database server's rack and the systems
   * that need its databases), and the Links panel keeps the record's own.
   */
  protected readonly links = httpResource<RecordLink[]>(() => {
    const url = `${apiBase}/records/${encodeURIComponent(this.id())}/links`;
    return this.kind() === 'system' ? { url, params: { includeComponents: true } } : { url };
  });
  protected readonly files = httpResource<Attachment[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/attachments`);

  /** The record's reminders (sub-project 5b). */
  protected readonly remindersData = httpResource<RecordReminders>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/reminders`);

  readonly recordId = computed(() => this.id());
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));
  /** The reminders as read; anything else (a failed read) shows no section. */
  protected readonly remindersRead = computed(() => {
    const read = this.remindersData.hasValue() ? this.remindersData.value() : undefined;
    return read && Array.isArray(read.items) ? read : undefined;
  });

  readonly reminders = computed(() => this.remindersRead()?.items ?? []);
  protected readonly reminderTag = computed(() => (this.loaded()?.isArchived ? null : plateTag(this.reminders())));

  /** What the page says after an email's Acknowledge link brought someone here. */
  protected readonly linkNotice = signal<LinkNotice | null>(null);

  protected readonly loaded = computed(() => (this.record.hasValue() ? this.record.value() : undefined));
  protected readonly parentSystem = computed(() => (this.system.hasValue() ? this.system.value() : undefined));
  protected readonly notFound = computed(() => isNotFound(this.record.error()));
  protected readonly failure = computed(() => (this.record.error() && !this.notFound() ? loadFailure(this.record.error()) : null));

  protected readonly sections = computed(() => {
    const record = this.loaded();
    return record ? readingLayout(record, this.types) : [];
  });

  protected readonly entryList = computed(() => (this.entries.hasValue() ? this.entries.value() : []));
  private readonly allLinks = computed(() => (this.links.hasValue() ? this.links.value() : []));
  protected readonly linkList = computed(() => this.allLinks().filter((link) => link.recordId === this.id()));
  /** The Links panel shows when there are links, on a component (its system), and to Editors who can add one. */
  protected readonly hasLinks = computed(() => this.linkList().length > 0 || this.loaded()?.kind === 'component' || (this.canEdit() && !this.loaded()?.isArchived));

  /** A link just added, flashed in the list. */
  protected readonly freshLink = signal<string | null>(null);

  /** A database server's page (spec 2 section 3a): its databases are shown as the sample's rack, after its servers. */
  protected readonly isServer = computed(() => !!this.loaded() && isDatabaseServer(this.loaded()!));

  /** A database's page: who needs it, and where to connect. */
  protected readonly isDatabasePage = computed(() => {
    const record = this.loaded();
    return !!record && record.kind === 'component' && isDatabase(record.templateId, record.templateName);
  });

  /** A database server's databases (its components on the Database template); the rest stay in Components. */
  private readonly databaseNodes = computed(() =>
    this.isServer() ? (this.loaded()?.components ?? []).filter((c) => isDatabase(c.templateId, this.templates.find(c.templateId)?.name)) : [],
  );

  protected readonly otherComponents = computed(() => (this.loaded()?.components ?? []).filter((c) => !this.databaseNodes().includes(c)));

  /** Each database's record, for its name on the server, instance and data owner: four reads at a time. */
  private readonly databaseRecords = resource({
    params: () => (this.databaseNodes().length > 0 ? this.databaseNodes().map((c) => c.id) : undefined),
    loader: ({ params }) => inBatches(params, 4, (id) => this.recordsService.get('component', id).catch(() => null)),
  });

  protected readonly rack = computed<RackDatabase[] | null>(() => {
    if (!this.isServer()) {
      return null;
    }

    const links = this.allLinks();
    const records = this.databaseRecords.hasValue() ? (this.databaseRecords.value() ?? []) : [];
    return this.databaseNodes().map((node) => {
      const record = records.find((r) => r?.id === node.id);
      return {
        id: node.id,
        name: node.name,
        shortDescription: node.shortDescription,
        databaseName: record ? member(record.values, 'databaseName') : null,
        instance: record ? member(record.values, 'instance') : null,
        dataOwner: record ? member(record.values['dataOwner'], 'name') : null,
        required: dependents(links, node.id, (id) => this.templates.find(id)?.name ?? ''),
      };
    });
  });

  /** The systems that need this server's databases, or this database. */
  protected readonly needs = computed(() => {
    const record = this.loaded();
    if (this.isServer()) {
      return needingSystems(this.allLinks(), this.databaseNodes());
    }

    return record && this.isDatabasePage() ? needingSystems(this.linkList(), [record]) : null;
  });

  /** Where to connect: a server's generic host name, or for a database, its server's. */
  protected readonly connect = computed(() => {
    const record = this.loaded();
    if (this.isServer()) {
      return connectTo(record!);
    }

    const server = this.parentSystem();
    if (!record || !this.isDatabasePage() || !server) {
      return null;
    }

    const host = connectTo(server);
    const name = member(record.values, 'databaseName');
    const instance = instanceText(member(record.values, 'instance'), server);
    return host ? { host: host.host, note: [`Generic host name of ${server.name}.`, name ? `Database ${name}${instance ? `, ${instance.charAt(0).toLowerCase()}${instance.slice(1)}` : ''}.` : null].filter(Boolean).join(' ') } : null;
  });

  protected readonly restore = computed(() => {
    const record = this.loaded();
    return record && this.isDatabasePage() && record.values['restoreProcedure'] ? { steps: stepsIn(record.values['restoreProcedure']) } : null;
  });

  /** A database server's plate counts its databases; a database's says who needs it. */
  protected readonly facts = computed<PlateFact[]>(() => {
    const needs = this.needs();
    if (this.isServer()) {
      const count = this.databaseNodes().length;
      const systems = needs?.length ?? 0;
      return [{ label: 'Databases', value: count === 1 ? '1 database' : `${count} databases`, sub: systems > 0 ? `Required by ${systems === 1 ? '1 system' : `${systems} systems`}` : 'No system links to them yet' }];
    }

    if (this.isDatabasePage() && needs) {
      const components = needs.flatMap((s) => s.components);
      return [
        {
          label: 'Required by',
          value: needs.length > 0 ? needs.map((s) => s.name).join(', ') : 'Nothing yet',
          sub: components.length > 0 ? `and ${needs.length === 1 ? 'its ' : ''}${components.join(', ')}` : null,
        },
      ];
    }

    return [];
  });

  /** On a database's plate: its instance and port under its name on the server. */
  protected readonly pinnedNotes = computed<Readonly<Record<string, string>>>(() => {
    const record = this.loaded();
    const note = record && this.isDatabasePage() ? instanceText(member(record.values, 'instance'), this.parentSystem()) : null;
    return note ? { databaseName: note } : NO_NOTES;
  });

  /** The index of the section the rack follows (the servers), or the last section. */
  protected readonly rackAfter = computed(() => {
    const index = this.sections().findIndex((s) => s.key === 'environments');
    return index >= 0 ? index : this.sections().length - 1;
  });

  /** A section's number, counting the rack where it sits. */
  protected sectionNumber(index: number): string {
    return this.pad(index + (this.rack() !== null && index > this.rackAfter() ? 1 : 0));
  }

  protected readonly databaseTemplate = SEEDED_TEMPLATES.database;

  protected readonly outline = computed<OutlineItem[]>(() => {
    const record = this.loaded();
    if (!record) {
      return [];
    }

    const items: OutlineItem[] = this.sections().map((s) => ({ id: `sec-${s.key}`, label: s.title, count: s.count }));
    if (this.rack() !== null) {
      items.splice(this.rackAfter() + 1, 0, { id: 'sec-panel-databases', label: 'Databases', count: this.rack()!.length });
    }

    const others = this.otherComponents();
    if (others.length > 0) {
      items.push({ id: 'sec-panel-components', label: 'Components', count: others.reduce((n, c) => n + 1 + c.children.length, 0) });
    }

    if (this.hasLinks()) {
      items.push({ id: 'sec-panel-links', label: 'Links', count: this.linkList().length + (record.kind === 'component' ? 1 : 0) });
    }

    if (this.hasFiles()) {
      items.push({ id: 'sec-panel-attachments', label: 'Attachments', count: this.attachments().length });
    }

    if (this.hasKnowledge()) {
      items.push({ id: 'sec-panel-knowledge', label: 'Problems', count: this.entryList().length });
    }

    if (this.remindersRead()) {
      items.push({ id: 'sec-panel-reminders', label: 'Reminders', count: this.reminders().filter((i) => i.state !== 'closed').length });
    }

    return items;
  });

  /** Editors and Administrators may mark a record reviewed (the API decides each request). */
  protected readonly canEdit = computed(() => {
    const roles = this.auth.user()?.roles ?? [];
    return roles.includes('Editor') || roles.includes('Administrator');
  });

  /** The review cycle that applies: the class's (a component's system's class). */
  protected readonly cycleDays = computed(() => {
    const record = this.loaded();
    const classCode = record?.kind === 'system' ? record.classCode : this.parentSystem()?.classCode;
    return this.lookups.find('SystemClass', classCode)?.reviewCycleDays ?? null;
  });

  /** Its template has a newer version an Editor can review (spec 2, section 3, "Template upgrade"). */
  protected readonly newerTemplate = computed(() => {
    const record = this.loaded();
    return !!record && this.canEdit() && !record.isArchived && record.templateCurrentVersion > record.templateVersion;
  });

  private readonly fromVersion = httpResource<TemplateVersion>(() => {
    const record = this.loaded();
    return record && this.newerTemplate() ? `${apiBase}/templates/${record.templateId}/versions/${record.templateVersion}` : undefined;
  });

  private readonly toVersion = httpResource<TemplateVersion>(() => {
    const record = this.loaded();
    return record && this.newerTemplate() ? `${apiBase}/templates/${record.templateId}/versions/${record.templateCurrentVersion}` : undefined;
  });

  /** "adds 3 fields, removes 2 and changes 5", once both versions have arrived. */
  protected readonly updateSummary = computed(() => {
    const record = this.loaded();
    const from = this.fromVersion.hasValue() ? this.fromVersion.value() : undefined;
    const to = this.toVersion.hasValue() ? this.toVersion.value() : undefined;
    if (!record || !from || !to) {
      return 'changes some fields';
    }

    const changes = templateChanges(record, from, to, this.types);
    const parts = [
      changes.added.length > 0 ? `adds ${changes.added.length === 1 ? '1 field' : `${changes.added.length} fields`}` : null,
      changes.removed.length > 0 ? `removes ${changes.removed.length}` : null,
      changes.changed.length > 0 ? `changes ${changes.changed.length}` : null,
    ].filter((part): part is string => part !== null);
    return parts.length === 0 ? 'changes no fields' : parts.length === 1 ? parts[0]! : `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}`;
  });

  /** Just updated to a newer template version (the template update page says so): what moved, what is empty. */
  protected readonly upgraded = signal(inject(Handover).take<UpgradeOutcome>(inject(ActivatedRoute).snapshot.paramMap.get('id'), 'upgraded'));
  protected readonly countWord = countWord;

  /** Set once this page's record has been marked reviewed; another record starts afresh. */
  protected readonly reviewedToday = linkedSignal({ source: () => this.id(), computation: () => false });

  /** The outline entry of the section in view. */
  protected readonly current = signal<string | null>(null);

  /** Set when the loading heading had focus (the shell puts it there): the screen's heading gets it once it arrives. */
  protected loadingFocused = false;

  private handled: string | null = null;

  constructor() {
    effect(() => {
      const record = this.loaded();
      if (record) {
        this.title.setTitle(`${this.view() === 'history' ? 'History · ' : ''}${record.name}${record.kind === 'component' ? ` · ${record.systemName}` : ''} · VITALS`);
      }
    });

    // When the record (or its absence) arrives, the heading that replaces the loading one takes its focus.
    afterRenderEffect(() => {
      const settled = this.loaded() !== undefined || this.notFound() || this.failure() !== null;
      if (settled && this.loadingFocused) {
        untracked(() => {
          this.loadingFocused = false;
          const active = this.document.activeElement;
          if (active === null || active === this.document.body) {
            this.host.nativeElement.querySelector<HTMLElement>('h1[data-focus]')?.focus({ preventScroll: true });
          }
        });
      }
    });

    // After a template update, its notice has the focus once it is on the page.
    let toldUpgraded = false;
    afterRenderEffect(() => {
      if (this.loaded() && this.upgraded() && !toldUpgraded) {
        toldUpgraded = true;
        untracked(() => this.host.nativeElement.querySelector<HTMLElement>('#done-title')?.focus({ preventScroll: true }));
      }
    });

    // An address with #sec-… or #kb-… goes to that section or entry once it is on the page. The outline is read so a
    // section that arrives later (links, attachments, knowledge entries) is still reached.
    afterRenderEffect(() => {
      const fragment = this.fragment();
      this.outline();
      const ready = this.loaded() !== undefined && (!fragment?.startsWith('kb-') || this.entries.hasValue());
      if (fragment && ready) {
        untracked(() => this.goTo(fragment));
      }
    });

    // Choosing the same #section again is a navigation the router skips: go there anyway.
    const router = this.router;
    router.events
      .pipe(
        filter((event): event is NavigationSkipped => event instanceof NavigationSkipped),
        takeUntilDestroyed(),
      )
      .subscribe((event) => {
        const fragment = router.parseUrl(event.url).fragment;
        if (fragment) {
          this.handled = null;
          this.goTo(fragment);
        }
      });

    // An email's Acknowledge link: once the record and its reminders are here, the dialog opens (for an Editor and a
    // reminder still open), or the page says why not; the link then leaves the address, so a reload doesn't open it again.
    effect(() => {
      const reminderId = this.acknowledgeLink();
      const record = this.loaded();
      const reminders = this.remindersRead();
      if (!reminderId || !record || !reminders) {
        return;
      }

      untracked(() => this.followLink(reminderId, record, reminders));
    });

    // The outline marks the section in view (where the browser can tell).
    afterRenderEffect((onCleanup) => {
      this.outline();
      if (typeof IntersectionObserver === 'undefined') {
        return;
      }

      const observer = new IntersectionObserver(
        (seen) => seen.filter((s) => s.isIntersecting).forEach((s) => this.current.set(s.target.id)),
        { rootMargin: '-160px 0px -65% 0px' },
      );
      this.host.nativeElement.querySelectorAll('.record__main .rsec').forEach((section) => observer.observe(section));
      onCleanup(() => observer.disconnect());
    });
  }

  /**
   * What the archived banner says: who archived the record and its components, when, and what that means. (Archiving
   * is the last change an archived record has, so its "updated" columns say who and when.)
   */
  protected readonly archivedText = computed(() => {
    const r = this.loaded();
    if (!r) {
      return '';
    }

    const count = r.components.reduce((n, c) => n + 1 + c.children.length, 0);
    const parts = r.kind === 'system' ? 'component' : 'sub-component';
    const what = count === 0 ? r.name : `${r.name} and its ${count === 1 ? `1 ${parts}` : `${count} ${parts}s`}`;
    const they = count === 0 ? ['It reads', 'it', 'it is', 'It is'] : ['They read', 'them', 'they are', 'They are'];
    return `${r.updatedBy} archived ${what} on ${formatMoment(r.updatedAt)}. ${they[0]} as before, but nothing on ${they[1]} can change until ${they[2]} restored. ${they[3]} left out of the Systems list unless “Show archived” is on, and out of expiry reminders.`;
  });

  /** The record was archived or restored: the page shows it as it is now, and says so. */
  protected archiveChanged(changed: RecordResponse): void {
    const count = changed.components.reduce((n, c) => n + 1 + c.children.length, 0);
    this.record.update(() => changed);
    this.toasts.show(
      changed.isArchived
        ? `Archived ${changed.name}${count === 0 ? '' : ` and its ${count === 1 ? '1 component' : `${count} components`}`}.`
        : `Restored ${changed.name}.`,
    );
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(changed.isArchived ? '#arch-title' : '#rec-title')?.focus(), { injector: this.injector });
  }

  /** The Attachments panel shows when there are files, and to Editors on an active record, who can add some. */
  protected readonly hasFiles = computed(() => this.attachments().length > 0 || (this.canEdit() && !this.loaded()?.isArchived));

  /** A file was added: the list is read again. */
  protected fileAdded(attachment: Attachment): void {
    this.files.reload();
    this.toasts.show(`Added ${attachment.fileName} to ${this.loaded()?.name ?? 'the record'}.`);
  }

  /** A file was deleted: it leaves the list at once, and focus goes to the Attachments heading. */
  protected fileDeleted(attachment: Attachment): void {
    this.files.update((files) => files?.filter((f) => f.id !== attachment.id));
    this.toasts.show(`Deleted ${attachment.fileName}.`);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#h-panel-attachments')?.focus(), { injector: this.injector });
  }

  /** The knowledge section shows when there are entries, and to Editors on an active record, who can add the first. */
  protected readonly hasKnowledge = computed(() => this.entryList().length > 0 || !!this.entries.error() || (this.canEdit() && !this.loaded()?.isArchived));

  /**
   * An entry was added or edited: the list is read again, and the page goes to the entry (its address names it, as
   * an entry opened from the Knowledge list does), open and flashed.
   */
  protected entrySaved(entry: KnowledgeEntry, added: boolean): void {
    this.toasts.show(added ? `Added ${entry.displayNumber} to ${entry.recordName}.` : `Saved ${entry.displayNumber}.`);
    this.entries.reload();
    this.handled = null;
    void this.router.navigate([], { fragment: entryAnchor(entry), replaceUrl: true });
  }

  /** A link was added: the list is read again (it orders links as the API does), and the new one flashes. */
  protected linkAdded(link: RecordLink): void {
    this.freshLink.set(link.id);
    this.links.reload();
    this.toasts.show(`Linked to ${link.otherRecordName}.`);
  }

  /** A link was removed: it leaves the list at once, and focus goes to the Links heading. */
  protected linkRemoved(link: RecordLink): void {
    this.links.update((links) => links?.filter((l) => l.id !== link.id));
    this.toasts.show(`Removed the link to ${link.otherRecordName}.`);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#h-panel-links')?.focus(), { injector: this.injector });
  }

  /** A review was recorded: the plate shows the new dates at once, and focus returns to the record's name. */
  protected reviewed(added: AddedReview): void {
    this.record.update((record) =>
      record ? { ...record, lastReviewedAt: added.lastReviewedAt, lastReviewedBy: added.review.reviewedBy, nextReviewDue: added.nextReviewDue } : record,
    );
    this.reviewedToday.set(true);
    this.toasts.show(`Marked reviewed. Next review due ${formatDay(added.nextReviewDue)}.`);
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#rec-title')?.focus(), { injector: this.injector });
  }

  /** The Reminders section's number, after the page's other panels. */
  protected readonly remindersNumber = computed(() =>
    this.number(1 + (this.otherComponents().length > 0 ? 1 : 0) + (this.hasLinks() ? 1 : 0) + (this.hasFiles() ? 1 : 0) + (this.hasKnowledge() ? 1 : 0)),
  );

  /** Opens the Acknowledge dialog on one of the record's reminders. */
  protected acknowledge(reminder: Reminder): void {
    const record = this.loaded();
    if (!record) {
      return;
    }

    void this.ackDialog()?.open({
      recordId: record.id,
      recordName: record.name,
      systemName: record.kind === 'component' ? (record.systemName ?? record.name) : record.name,
      component: record.kind === 'component',
      subject: reminder.subject,
      fieldKey: reminder.fieldKey,
      itemId: reminder.itemId,
      dueOn: reminder.dueOn,
      reminderId: reminder.id,
    });
  }

  /** A reminder was acknowledged: the reminders are read again, and the notice from an email's link has done its work. */
  protected acknowledged(): void {
    this.remindersData.reload();
    if (this.linkNotice()?.tone === 'new') {
      this.linkNotice.set(null);
    }
  }

  private followLink(reminderId: string, record: RecordResponse, reminders: RecordReminders): void {
    void this.router.navigate([], { queryParams: { acknowledge: null }, queryParamsHandling: 'merge', replaceUrl: true, preserveFragment: true });
    const reminder = reminders.items.find((i) => i.id === reminderId);
    const seeIt = (title: string, text: string, tone: 'new' | 'go' = 'new', icon: IconName = 'mail', small = 'From email'): LinkNotice => ({ tone, icon, small, title, text, seeIt: true });
    if (!reminder) {
      this.linkNotice.set(seeIt('This reminder isn’t on this record', `The link may be from an email about another record, or the reminder was removed. ${record.name}’s reminders are below.`));
    } else if (reminder.state === 'closed') {
      const closed = reminder.closed;
      const why =
        closed?.reason === 'renewed' ? `its date was changed${closed.by ? ` by ${closed.by}` : ''}` : closed?.reason === 'reviewed' ? `${record.name} was marked reviewed${closed.by ? ` by ${closed.by}` : ''}` : 'it closed';
      this.linkNotice.set(seeIt('This reminder is closed', `On ${formatShortDay((closed?.at ?? '').slice(0, 10) || reminder.dueOn)} ${why}, so there is nothing to acknowledge.`, 'go', 'check', 'Done'));
    } else if (reminder.state === 'acknowledged') {
      const last = reminder.events.filter((e) => e.kind === 'acknowledged').at(-1)!;
      const day = last.at.slice(0, 10) === isoDay(new Date()) ? 'today' : `on ${formatShortDay(last.at.slice(0, 10))}`;
      const at = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(last.at));
      const until = quietUntil(last, reminder).replace('Quiet ', '');
      this.linkNotice.set(seeIt(`${last.by} already acknowledged this ${day} at ${at}`, `“${last.note}” It stays quiet ${until}. Nothing more to do unless the plan changes.`, 'go', 'check', 'Done'));
    } else if (record.isArchived) {
      this.linkNotice.set(seeIt(`${record.name} is archived`, 'Its reminders close at the next run. Restore it to acknowledge them.', 'new', 'archive', 'Archived'));
    } else if (!this.canEdit()) {
      const owner = record.ownerName ?? this.parentSystem()?.ownerName;
      this.linkNotice.set(
        seeIt('Only Editors can acknowledge reminders', `You can read ${record.name} and its reminders. To record what was done, ask ${owner ? `${owner}, the owner, or ` : ''}an Editor to acknowledge it.`, 'new', 'lock', 'Editors'),
      );
    } else {
      const what = reminder.subject === 'review' ? 'overdue review' : kindLabel(reminder).toLowerCase();
      this.linkNotice.set({
        tone: 'new',
        icon: 'mail',
        small: 'From email',
        title: 'Opened from a reminder email',
        text: `The dialog is open for the ${what} the email named. Close it to read ${record.name} first; Acknowledge stays in the Reminders section below.`,
        seeIt: false,
      });
      afterNextRender(() => this.acknowledge(reminder), { injector: this.injector });
    }
  }

  /** The number of the next section after the template's (and the rack's): "07". */
  protected number(offset: number): string {
    return String(this.sections().length + (this.rack() !== null ? 1 : 0) + offset).padStart(2, '0');
  }

  protected pad(index: number): string {
    return String(index + 1).padStart(2, '0');
  }

  private goTo(fragment: string): void {
    const key = `${this.id()}#${fragment}`;
    if (this.handled === key) {
      return;
    }

    const target = this.document.getElementById(fragment);
    if (!target) {
      return;
    }

    this.handled = key;
    if (fragment.startsWith('kb-')) {
      const entry = this.entryList().find((e) => entryAnchor(e) === fragment);
      if (entry) {
        this.knowledge()?.open(entry.id);
      }

      target.scrollIntoView?.({ block: 'start' });
      target.classList.remove('flash');
      void target.offsetWidth;
      target.classList.add('flash');
      target.querySelector<HTMLElement>('.kb__toggle')?.focus({ preventScroll: true });
    } else {
      target.scrollIntoView?.({ block: 'start' });
      target.querySelector<HTMLElement>('.rsec__title')?.focus({ preventScroll: true });
    }
  }
}
