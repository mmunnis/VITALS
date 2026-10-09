import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { PublishedField, TemplateDefinition } from '../../api/types';
import { Icon } from '../../shared/icon';
import { type DraftField, type DraftSection, type PlacedProblem, baseField, fieldMark, fixedField, isCoreField } from './draft-model';
import { kindOf, typeWords } from './field-kinds';

/** A change the panel makes to its field. */
export type FieldChange = Partial<Omit<DraftField, 'id'>>;

/**
 * A field's settings (the editor sample's panel, the field's own plate): its label (saying what it was), its key (which
 * follows the label until a version with the field is published, then is fixed with its type), its type (another can
 * be chosen until then), its section, its help, Required and Pinned; for a core field, why it stays. Then its type's own
 * settings and how it will look on the edit page (projected), and Remove field. The draft's problems show on their
 * inputs.
 */
@Component({
  selector: 'app-field-panel',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './field-panel.html',
  styleUrl: './field-panel.css',
})
export class FieldPanel {
  readonly field = input.required<DraftField>();
  readonly section = input.required<DraftSection>();
  readonly sections = input.required<readonly DraftSection[]>();
  readonly base = input<TemplateDefinition | null>(null);
  readonly published = input<readonly PublishedField[]>([]);
  /** The version the draft becomes ("It's fixed once version 4 is published"). */
  readonly next = input.required<number>();
  readonly problems = input<readonly PlacedProblem[]>([]);
  /** The key the label gives (unique), and whether the key follows the label now. */
  readonly labelKey = input.required<string>();
  /** A key another field has, or a published version had. */
  readonly takenKey = input(false);

  readonly edit = output<FieldChange>();
  readonly moveTo = output<string>();
  readonly retype = output();
  readonly remove = output();
  readonly dismiss = output();

  protected readonly kind = computed(() => kindOf(this.field().type));
  protected readonly core = computed(() => isCoreField(this.field().key));
  protected readonly fixed = computed(() => fixedField(this.field(), this.published()));
  protected readonly isNew = computed(() => fieldMark(this.field(), this.section().key, this.base()) === 'new' || (!this.base() && !this.fixed()));
  protected readonly was = computed(() => {
    const was = baseField(this.base(), this.field().key);
    return was && was.label !== this.field().label ? was.label : null;
  });

  protected readonly position = computed(() => `${this.section().title || 'Untitled section'} · ${this.section().fields.findIndex((f) => f.id === this.field().id) + 1} of ${this.section().fields.length}`);
  protected readonly subtitle = computed(() => {
    const parts = [typeWords(this.field().type, this.field().settings), `in ${this.section().title || 'an untitled section'}`];
    if (this.core()) {
      parts.push('core field');
    } else if (this.isNew() && this.base()) {
      parts.push('new in this draft');
    }

    return parts.join(' · ');
  });

  /** The key follows the label while it is the key the label gives. */
  protected readonly follows = computed(() => this.field().key === this.labelKey());

  protected problem(at: string): string | null {
    return this.problems().find((p) => p.at === at)?.message ?? null;
  }

  protected readonly keyProblem = computed(() => (this.takenKey() ? 'Another field has this key, or a published version had it. Choose another.' : this.problem('key')));

  protected label(event: Event): void {
    this.edit.emit({ label: (event.target as HTMLInputElement).value });
  }

  protected key(event: Event): void {
    this.edit.emit({ key: (event.target as HTMLInputElement).value.trim() });
  }

  protected fromLabel(): void {
    this.edit.emit({ key: this.labelKey() });
  }

  protected help(event: Event): void {
    this.edit.emit({ help: (event.target as HTMLTextAreaElement).value });
  }

  protected check(name: 'required' | 'pinned', event: Event): void {
    this.edit.emit({ [name]: (event.target as HTMLInputElement).checked });
  }

  protected moveToSection(event: Event): void {
    this.moveTo.emit((event.target as HTMLSelectElement).value);
  }
}
