import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Schemas } from '../../api/types';
import { Icon } from '../../shared/icon';
import { type DraftField, type PlacedProblem, type Settings, isCoreField } from './draft-model';
import { ITEM_KINDS, kindOf } from './field-kinds';
import { LinkTypes } from './link-types';
import { NumberSettings } from './number-settings';
import { ServerColumns } from './server-columns';
import { problemAt, withSetting } from './settings-words';
import { TableColumns } from './table-columns';
import { TextSettings } from './text-settings';

/**
 * A field's type's own settings, as Vitals.Core defines them (the admin screens spec 4.3): a text's length and lines,
 * a number's range, whether a date is watched, an external reference's system, a list's item type (fixed once
 * published) and its items' settings, a table's columns, which parts of a server a list of servers shows, and which link
 * types a "Link to a system" allows. A type with none says so.
 */
@Component({
  selector: 'app-type-settings',
  imports: [Icon, LinkTypes, NumberSettings, ServerColumns, TableColumns, TextSettings],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './type-settings.html',
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-4); padding-top: var(--s-4); border-top: var(--line) solid var(--c-hairline); }
    .k { display: flex; align-items: center; gap: var(--s-2); font: 700 var(--fs-md)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .tcode { display: inline-flex; align-items: center; padding: 0 var(--s-1); border-radius: var(--r-1); background: var(--c-block); color: var(--c-on-block); font: 700 var(--fs-3xs)/1.6 var(--f-label); letter-spacing: var(--tracking-label); }
    .fixed { display: flex; align-items: center; gap: var(--s-2); min-height: var(--control-h); padding: 0 var(--s-3); border: var(--line) dashed var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-md); }
    .fixed small { margin-left: auto; font-size: var(--fs-xs); color: var(--c-steel); }
    .help, .check small { font-size: var(--fs-xs); }
    @media (forced-colors: active) { .tcode { border: var(--line) solid; } }
  `,
  host: { role: 'group', 'aria-labelledby': 'fpk-t' },
})
export class TypeSettings {
  readonly field = input.required<DraftField>();
  /** The field as the version the draft started from has it (a list's item type and a table's columns are fixed from it). */
  readonly before = input<Schemas['FieldDefinitionResponse'] | null>(null);
  /** It is published: a list's item type is fixed. */
  readonly published = input(false);
  readonly problems = input<readonly PlacedProblem[]>([]);
  readonly changed = output<Settings | null>();

  protected readonly itemKinds = ITEM_KINDS;
  protected readonly kind = computed(() => kindOf(this.field().type));
  protected readonly settings = computed(() => this.field().settings);
  protected readonly item = computed(() => {
    const item = this.settings()?.['itemType'];
    return typeof item === 'string' ? item : '';
  });

  protected readonly itemSettings = computed(() => {
    const value = this.settings()?.['itemSettings'];
    return value && typeof value === 'object' && !Array.isArray(value) ? (value as Settings) : null;
  });

  protected readonly itemFixed = computed(() => this.published() || isCoreField(this.field().key));
  protected readonly itemKind = computed(() => kindOf(this.item()));

  /** The server columns the earlier version shows (null for a field it didn't have). */
  protected readonly columnsBefore = computed(() => {
    const before = this.before();
    if (!before) {
      return null;
    }

    const holder = before.type === 'list' ? (before.settings?.['itemSettings'] as Settings | undefined) : before.settings;
    const columns = holder?.['columns'];
    return Array.isArray(columns) && columns.length > 0 ? (columns as string[]) : ['host', 'ips', 'role', 'environment', 'url', 'notes'];
  });

  /** The keys of the table's columns the earlier version has. */
  protected readonly publishedColumns = computed(() => {
    const columns = this.published() ? this.before()?.settings?.['columns'] : null;
    return Array.isArray(columns) ? columns.map((c) => (c && typeof c === 'object' ? String((c as Record<string, unknown>)['key']) : '')) : [];
  });

  protected problem(at: string): string | null {
    return problemAt(this.problems(), at);
  }

  protected chooseItem(event: Event): void {
    const itemType = (event.target as HTMLSelectElement).value;
    this.changed.emit(itemType ? { itemType } : null);
  }

  protected items(settings: Settings | null): void {
    this.changed.emit(settings ? { itemType: this.item(), itemSettings: settings } : { itemType: this.item() });
  }

  protected set(name: string, value: unknown): void {
    this.changed.emit(withSetting(this.settings(), name, value));
  }

  protected setItem(name: string, value: unknown): void {
    this.items(withSetting(this.itemSettings(), name, value));
  }

  protected text(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected checked(event: Event): boolean {
    return (event.target as HTMLInputElement).checked;
  }
}
