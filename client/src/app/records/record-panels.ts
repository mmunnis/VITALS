import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Attachment, ComponentNode, KnowledgeEntry, RecordLink, RecordResponse } from '../api/types';
import { AttachmentFile } from '../fields/types/attachment';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';
import { templateCode } from '../shared/template-codes';

/** A system's components (two levels) or a component's sub-components, each linked, with its kind, type and entries. */
@Component({
  selector: 'app-components-table',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="tbl-wrap">
      <table class="tbl tbl--stack">
        <thead><tr><th scope="col">Component</th><th scope="col">Kind</th><th scope="col">Type</th><th scope="col" class="t-right">Knowledge entries</th></tr></thead>
        <tbody>
          @for (row of rows(); track row.id) {
            <tr>
              <td data-label="Component">
                @if (row.depth > 0) {
                  <span class="muted" aria-hidden="true">↳ </span>
                }
                <a [routerLink]="['/components', row.id]"><strong>{{ row.name }}</strong></a>
                @if (row.shortDescription) {
                  <span class="cell-sub">{{ row.shortDescription }}</span>
                }
              </td>
              <td data-label="Kind">{{ row.kind }}</td>
              <td data-label="Type">{{ row.type }}</td>
              <td data-label="Entries" class="t-right"><span class="mono">{{ row.entries }}</span></td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class ComponentsTable {
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);

  readonly components = input.required<readonly ComponentNode[]>();
  readonly entries = input.required<readonly KnowledgeEntry[]>();

  protected readonly rows = computed(() =>
    this.components().flatMap((node) => [this.row(node, 0), ...node.children.map((child) => this.row(child, 1))]),
  );

  private row(node: ComponentNode, depth: number) {
    return {
      id: node.id,
      name: node.name,
      shortDescription: node.shortDescription,
      depth,
      kind: this.templates.find(node.templateId)?.name ?? '',
      type: node.typeCode ? this.lookups.label('SystemType', node.typeCode) : '',
      entries: this.entries().filter((e) => e.recordId === node.id).length,
    };
  }
}

/**
 * The record's links in both directions, each with its label as this record sees it ("Depends on", "Required by"), the
 * other record (its class letter or its template's code, its system for a component, marked when archived) and the
 * link's note. A component's page starts with the system it is part of. Editors can remove a link (the page asks first).
 */
@Component({
  selector: 'app-links-list',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="rel">
      @if (partOf(); as system) {
        <li>
          <span class="label">Part of</span>
          <span>
            @if (system.classCode) {
              <span class="cls" aria-hidden="true">{{ system.classCode }}</span>
            }
            <a [routerLink]="['/systems', system.id]">{{ system.name }}</a>
            <span class="rel__note">The system this component belongs to.{{ siblings() ? ' Its other components: ' + siblings() + '.' : '' }}</span>
          </span>
        </li>
      }
      @for (row of rows(); track row.link.id) {
        @let link = row.link;
        <li [class.has-act]="canEdit()" [class.is-new]="link.id === fresh()">
          <span class="label">{{ link.label }}</span>
          <span>
            @if (link.otherRecordKind === 'system') {
              <span class="cls" aria-hidden="true">{{ link.otherRecordClassCode ?? '–' }}</span>
            } @else {
              <span class="ftype" aria-hidden="true">{{ row.code }}</span>
            }
            <a [routerLink]="['/', link.otherRecordKind === 'system' ? 'systems' : 'components', link.otherRecordId]">{{ link.otherRecordName }}</a>
            @if (link.otherRecordKind === 'component' && link.otherRecordSystemName) {
              {{ ' ' }}<span class="sub">· {{ link.otherRecordSystemName }}</span>
            }
            @if (link.otherRecordIsArchived) {
              {{ ' ' }}<span class="stag stag--quiet"><span>Archived</span></span>
            }
            @if (link.note) {
              <span class="rel__note">{{ link.note }}</span>
            }
          </span>
          @if (canEdit()) {
            <span class="rel__act">
              <button class="btn btn--sm btn--icon btn--quiet" type="button" [attr.aria-label]="'Remove link: ' + link.label.toLowerCase() + ' ' + link.otherRecordName" (click)="remove.emit(link)"><app-icon name="unlink" /></button>
            </span>
          }
        </li>
      } @empty {
        @if (!partOf()) {
          <li><span class="label">None yet</span><span class="muted">No links yet. Add one to show what {{ name() }} depends on, integrates with or replaces.</span></li>
        }
      }
    </ul>
  `,
})
export class LinksList {
  private readonly templates = inject(TemplatesService);

  readonly links = input.required<readonly RecordLink[]>();

  /** On a component's page: its system. */
  readonly partOf = input<RecordResponse | undefined>();

  /** On a component's page: this component's id, left out of its system's other components. */
  readonly recordId = input<string>();

  /** The record's name, for the empty list. */
  readonly name = input('this record');

  /** Editors may remove links (never on an archived record's page). */
  readonly canEdit = input(false);

  /** A link just added, shown with the sample's flash. */
  readonly fresh = input<string | null>(null);

  /** "Remove link" was pressed on a link: the page confirms. */
  readonly remove = output<RecordLink>();

  protected readonly rows = computed(() =>
    this.links().map((link) => ({ link, code: templateCode(link.otherRecordTemplateId, this.templates.find(link.otherRecordTemplateId)?.name ?? '') })),
  );

  protected readonly siblings = computed(() =>
    (this.partOf()?.components ?? [])
      .filter((c) => c.id !== this.recordId())
      .map((c) => c.name)
      .join(', '),
  );
}

/** The record's attachments: images in place, other files as download links. */
@Component({
  selector: 'app-attachments-list',
  imports: [AttachmentFile],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="files">
      @for (file of attachments(); track file.id) {
        <app-attachment-file [attachment]="file" />
      }
    </div>
  `,
})
export class AttachmentsList {
  readonly attachments = input.required<readonly Attachment[]>();
}
