import { ChangeDetectionStrategy, Component, type ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { PublishedField } from '../../api/types';
import { keyFor } from '../../records/edit/new-field';
import { Icon } from '../../shared/icon';
import { LookupsService } from '../../shared/lookups.service';
import { type DraftField, type DraftModel, type Settings, keysBut, newFieldId } from './draft-model';
import { COLUMN_KINDS, FIELD_KINDS, ITEM_KINDS, kindOf } from './field-kinds';

/** What the dialog adds: the field, and the section it goes into. */
export interface AddedField {
  readonly field: DraftField;
  readonly section: string;
}

/**
 * Add field (the admin screens spec 4.3, with the type tiles of "Add field to this record"): first the type, then its
 * label, its key (from the label until typed), its section, what a list holds or a table's columns, and its help.
 * Required, pinned and the type's other settings are in the field's settings once it's added. "Choose another type"
 * opens the tiles for a field not yet published: choosing one changes its type at once.
 */
@Component({
  selector: 'app-field-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './field-dialog.html',
  styleUrl: './field-dialog.css',
})
export class FieldDialog {
  private readonly lookups = inject(LookupsService);
  private readonly injector = inject(Injector);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly model = input.required<DraftModel>();
  /** The section whose "Add field" opened it. */
  readonly section = input.required<string>();
  readonly published = input<readonly PublishedField[]>([]);
  /** The version the draft becomes. */
  readonly next = input.required<number>();
  /** The field whose type changes ("Choose another type"), or null to add one. */
  readonly retyping = input<DraftField | null>(null);

  readonly added = output<AddedField>();
  readonly retyped = output<{ readonly type: string; readonly settings: Settings | null }>();
  readonly closed = output();

  protected readonly kinds = FIELD_KINDS;
  protected readonly itemKinds = ITEM_KINDS;
  protected readonly columnKinds = COLUMN_KINDS;

  protected readonly type = signal('');
  protected readonly label = signal('');
  protected readonly key = signal('');
  protected readonly keyTyped = signal(false);
  protected readonly into = signal('');
  protected readonly item = signal('');
  protected readonly help = signal('');
  protected readonly columns = signal<{ label: string; type: string }[]>([]);
  protected readonly tried = signal(false);

  protected readonly chosen = computed(() => (this.type() ? kindOf(this.type()) : null));
  protected readonly title = computed(() => {
    const retyping = this.retyping();
    if (retyping) {
      return `Choose another type for ${retyping.label || 'the new field'}`;
    }

    return `Add field to ${this.model().sections.find((s) => s.key === this.into())?.title || 'the untitled section'}`;
  });

  /** The key the label gives, unique among the draft's keys and every published one. */
  protected readonly labelKey = computed(() => (this.label().trim() ? keyFor(this.label(), keysBut(this.model(), null, this.published())) : ''));
  protected readonly shownKey = computed(() => (this.keyTyped() ? this.key() : this.labelKey()));
  /** A typed key another field has, or a published version had. */
  protected readonly keyTaken = computed(() => this.keyTyped() && !!this.key() && keysBut(this.model(), null, this.published()).has(this.key()));

  constructor() {
    afterNextRender(() => {
      this.into.set(this.section());
      this.dialog().nativeElement.showModal();
      this.focus('.type');
    });
  }

  protected choose(type: string): void {
    if (this.retyping()) {
      this.columns.set(type === 'table' ? [{ label: 'Name', type: 'text' }] : []);
      this.retyped.emit({ type, settings: this.settingsFor(type) });
      this.dialog().nativeElement.close();
      return;
    }

    this.type.set(type);
    this.columns.set(type === 'table' ? [{ label: '', type: 'text' }] : []);
    this.focus('#af-label');
  }

  protected back(): void {
    this.type.set('');
    this.tried.set(false);
    this.focus('.type');
  }

  protected typedKey(event: Event): void {
    this.key.set((event.target as HTMLInputElement).value.trim());
    this.keyTyped.set(true);
  }

  protected setColumn(index: number, change: Partial<{ label: string; type: string }>): void {
    this.columns.update((columns) => columns.map((c, i) => (i === index ? { ...c, ...change } : c)));
  }

  protected addColumn(): void {
    this.columns.update((columns) => [...columns, { label: '', type: 'text' }]);
    this.focus('.cols li:last-child input');
  }

  protected removeColumn(index: number): void {
    this.columns.update((columns) => columns.filter((_, i) => i !== index));
  }

  protected add(event: Event): void {
    event.preventDefault();
    const type = this.type();
    if (!type) {
      return;
    }

    this.tried.set(true);
    if (!this.label().trim()) {
      this.focus('#af-label');
      return;
    }

    if (this.keyTaken()) {
      this.focus('#af-key');
      return;
    }

    if (type === 'list' && !this.item()) {
      this.focus('#af-item');
      return;
    }

    this.added.emit({
      section: this.into(),
      field: {
        id: newFieldId(),
        key: this.shownKey() || this.labelKey(),
        label: this.label().trim(),
        type,
        settings: this.settingsFor(type),
        help: this.help().trim(),
        required: false,
        pinned: false,
      },
    });
    this.dialog().nativeElement.close();
  }

  /** A new field's settings: a list's item type, a table's columns (keys from their labels), the link types on offer. */
  private settingsFor(type: string): Settings | null {
    switch (type) {
      case 'list':
        return { itemType: this.item() || 'contact' };
      case 'table': {
        const taken = new Set<string>(['id']);
        const columns = this.columns()
          .filter((c) => c.label.trim())
          .map((c) => {
            const key = keyFor(c.label, taken, 'column');
            taken.add(key);
            return { key, label: c.label.trim(), type: c.type };
          });
        return { columns };
      }
      case 'recordLink': {
        const codes = this.lookups.values('LinkType').filter((t) => t.isActive).map((t) => t.code);
        return codes.length > 0 ? { linkTypes: codes } : null;
      }
      default:
        return null;
    }
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  private focus(selector: string): void {
    afterNextRender(() => this.dialog().nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
