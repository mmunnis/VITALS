import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type RecordLookupItem } from '../api/types';
import { templateCode } from './template-codes';

/** Shorter text finds nothing (the API's own rule, RecordService.MinLookupLength). */
export const MIN_LOOKUP = 2;

/** The record picker's three groups, in the order they are shown. */
export type LookupGroupKey = 'systems' | 'components' | 'hosts';

export interface LookupGroup {
  readonly key: LookupGroupKey;
  readonly title: string;
  readonly items: readonly RecordLookupItem[];
}

const TITLES: Readonly<Record<LookupGroupKey, string>> = { systems: 'Systems', components: 'Components and databases', hosts: 'Host names' };

/** The results by group (systems, components and databases, host names), leaving out empty groups. */
export function lookupGroups(items: readonly RecordLookupItem[]): LookupGroup[] {
  const of = (key: LookupGroupKey) =>
    items.filter((item) => (item.match === 'host' ? 'hosts' : item.kind === 'system' ? 'systems' : 'components') === key);
  return (['systems', 'components', 'hosts'] as const).map((key) => ({ key, title: TITLES[key], items: of(key) })).filter((group) => group.items.length > 0);
}

/** Where a record sits, as the picker names it: "Harbor HR", or "Harbor HR › Payroll export feed" for a component. */
export function placeOf(item: Pick<RecordLookupItem, 'kind' | 'name' | 'systemName'>): string {
  return item.kind === 'component' && item.systemName ? `${item.systemName} › ${item.name}` : item.name;
}

/** What kind of record it is, as the picker's end column says it: System, Infrastructure, or a component's template. */
export function kindOf(item: Pick<RecordLookupItem, 'kind' | 'typeCode' | 'templateName'>): string {
  return item.kind === 'system' ? (item.typeCode?.toLowerCase() === 'infrastructure' ? 'Infrastructure' : 'System') : item.templateName || 'Component';
}

/** The block a result starts with: a system's class letter, a component's template code ("DB"), or a host's server. */
export function keyOf(item: RecordLookupItem): { readonly kind: 'sys' | 'comp' | 'host'; readonly text: string } {
  if (item.match === 'host') {
    return { kind: 'host', text: '' };
  }

  return item.kind === 'system' ? { kind: 'sys', text: item.classCode ?? '–' } : { kind: 'comp', text: templateCode(item.templateId, item.templateName) };
}

/**
 * How a host name sits in its record, in the sample's words: "Server in Harbor HR › Payroll export feed", "DNS alias of
 * sqlclus01-n1, a server in SQLCLUS01", "Generic host name of SQLCLUS01". The record's name is the part to stress.
 */
export function hostPlace(item: RecordLookupItem): { readonly before: string; readonly strong: string } {
  const where = item.kind === 'component' && item.systemName ? { before: `${item.systemName} › `, strong: item.name } : { before: '', strong: item.name };
  const host = item.host;
  if (!host || host.source === 'server') {
    return { before: `Server in ${where.before}`, strong: where.strong };
  }

  if (host.source === 'serverAlias') {
    return { before: `DNS alias of ${(host.serverHost ?? '').split('.')[0]}, a server in ${where.before}`, strong: where.strong };
  }

  // A list of DNS aliases names one of them: "DNS alias of SQLCLUS01".
  const label = host.fieldLabel.replace(/aliases$/i, (word) => word.slice(0, -2));
  return { before: `${label} of ${where.before}`, strong: where.strong };
}

/**
 * The record picker's lookup (`GET records/lookup`, spec 2 section 5 item 4): active systems and components by name or
 * alias, and host names from their start. One request per search; the picker drops answers to older ones.
 */
@Injectable({ providedIn: 'root' })
export class RecordLookup {
  private readonly http = inject(HttpClient);

  find(q: string): Promise<RecordLookupItem[]> {
    return firstValueFrom(this.http.get<RecordLookupItem[]>(`${apiBase}/records/lookup`, { params: { q } }));
  }
}
