import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { RecordLink, RecordResponse } from '../api/types';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { actionFailure, conflictOf, isNotFound } from '../shared/problems';
import { TemplatesService } from '../shared/templates.service';
import { type LinkEnd, LinkEndChip } from './link-ends';
import { LinksService } from './links.service';

/** The other record of a link, as a chip shows it. */
export function otherEnd(link: RecordLink, templateName: string): LinkEnd {
  return {
    kind: link.otherRecordKind,
    name: link.otherRecordName,
    classCode: link.otherRecordClassCode,
    templateId: link.otherRecordTemplateId,
    templateName,
    systemName: link.otherRecordSystemName,
  };
}

/**
 * "Remove this link?" (the approved sample record-picker.html): how the link reads on both records, and that both stop
 * showing it. Cancel has the focus. A link someone else removed first is gone either way.
 */
@Component({
  selector: 'app-remove-link-dialog',
  imports: [Icon, LinkEndChip],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal modal--sm" #dialog aria-labelledby="rm-title" aria-describedby="rm-lede" (close)="closed()">
      <form (submit)="remove($event)">
        <div class="modal__head">
          <h2 id="rm-title">Remove this link?</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        @if (link(); as l) {
          <div class="modal__body">
            <div class="ways" role="group" aria-labelledby="rm-ways-k">
              <p class="ways__k label" id="rm-ways-k">It reads</p>
              <ul>
                <li>
                  <span class="ways__on">On <b>{{ record().name }}</b></span>
                  <span class="label">{{ l.label }}</span>
                  <span class="ways__to"><app-link-end [end]="other()!" /></span>
                </li>
                <li>
                  <span class="ways__on">On <b>{{ l.otherRecordName }}</b></span>
                  <span class="label">{{ otherLabel() }}</span>
                  <span class="ways__to"><app-link-end [end]="thisEnd()" /></span>
                </li>
              </ul>
            </div>
            @if (problem(); as problem) {
              <p class="dlg-err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
            }
            <p class="modal__lede" id="rm-lede">Both records stop showing it{{ l.note ? ', and its note goes with it' : '' }}. Nothing else on either record changes. You can add it again later.</p>
          </div>
        }
        <div class="modal__foot">
          <button class="btn" type="button" #cancel (click)="close()">Cancel</button>
          <button class="btn btn--danger" type="submit" [attr.aria-disabled]="saving() || null"><app-icon name="unlink" />{{ saving() ? 'Removing…' : 'Remove link' }}</button>
        </div>
      </form>
    </dialog>
  `,
})
export class RemoveLinkDialog {
  private readonly service = inject(LinksService);
  private readonly lookups = inject(LookupsService);
  private readonly templates = inject(TemplatesService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly cancel = viewChild.required<ElementRef<HTMLButtonElement>>('cancel');

  readonly record = input.required<RecordResponse>();
  readonly system = input<RecordResponse | undefined>();

  /** The link was removed (or someone else removed it first). */
  readonly removed = output<RecordLink>();

  protected readonly link = signal<RecordLink | null>(null);
  protected readonly saving = signal(false);
  protected readonly problem = signal<string | null>(null);

  protected readonly other = computed(() => {
    const link = this.link();
    return link ? otherEnd(link, this.templates.find(link.otherRecordTemplateId)?.name ?? '') : null;
  });

  /** How the other record reads it: the other half of the link type. */
  protected readonly otherLabel = computed(() => {
    const link = this.link();
    const type = this.lookups.find('LinkType', link?.linkTypeCode);
    if (!link || !type) {
      return link?.label ?? '';
    }

    return link.direction === 'outgoing' ? (type.inverseLabel ?? type.label) : type.label;
  });

  protected readonly thisEnd = computed<LinkEnd>(() => {
    const r = this.record();
    return { kind: r.kind, name: r.name, classCode: r.kind === 'system' ? r.classCode : (this.system()?.classCode ?? null), templateId: r.templateId, templateName: r.templateName, systemName: r.systemName };
  });

  open(link: RecordLink): void {
    this.link.set(link);
    this.problem.set(null);
    this.dialog().nativeElement.showModal();
    this.cancel().nativeElement.focus();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closed(): void {
    this.saving.set(false);
  }

  protected async remove(event: Event): Promise<void> {
    event.preventDefault();
    const link = this.link();
    if (!link || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      await this.service.remove(link.id);
      this.close();
      this.removed.emit(link);
    } catch (error) {
      if (isNotFound(error)) {
        this.close();
        this.removed.emit(link);
      } else {
        this.problem.set(conflictOf(error)?.title ?? actionFailure(error, 'remove links'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
