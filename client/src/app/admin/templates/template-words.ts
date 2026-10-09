import type { TemplateAppliesTo, TemplateRegisterItem } from '../../api/types';
import { dayWords, longDate, timeOf } from '../admin-words';

/** The name VITALS writes for its own work: the templates it installs were published by "System". */
export const SYSTEM_NAME = 'System';

/** "system" and "systems", or "component" and "components". */
export function unitOf(kind: TemplateAppliesTo): readonly [string, string] {
  return kind === 'system' ? ['system', 'systems'] : ['component', 'components'];
}

/** "1 system", "7 components". */
export function records(n: number, kind: TemplateAppliesTo): string {
  const [one, many] = unitOf(kind);
  return `${n.toLocaleString('en-US')} ${n === 1 ? one : many}`;
}

/** Who did it: "you", VITALS for its own work, or the person's name. */
export function byWho(name: string, me: string | undefined): string {
  return name === me ? 'you' : name === SYSTEM_NAME ? 'VITALS' : name;
}

/** When, for a moment named on these pages: "today at 14:41", or "Jun 12, 2026". */
export function whenWords(at: string, now: Date): string {
  const moment = new Date(at);
  return dayWords(moment, now) === 'today' ? `today at ${timeOf(moment)}` : longDate(moment);
}

/**
 * The current version's line: "Published Jun 12, 2026 by Sam Whitaker", "Published Jan 14, 2025, when VITALS was
 * installed" (VITALS's own version 1), or "Not published yet".
 */
export function publishedWords(item: Pick<TemplateRegisterItem, 'currentVersion' | 'publishedAt' | 'publishedBy'>, me: string | undefined, now: Date): string {
  if (item.currentVersion === 0 || !item.publishedAt || !item.publishedBy) {
    return 'Not published yet';
  }

  const when = whenWords(item.publishedAt, now);
  return item.publishedBy === SYSTEM_NAME && item.currentVersion === 1
    ? `Published ${when}, when VITALS was installed`
    : `Published ${when} by ${byWho(item.publishedBy, me)}`;
}

/** The draft's line: who saved it last, and when ("saved today at 14:30", "saved Sep 30"). */
export function draftWords(draft: { readonly updatedAt: string; readonly updatedBy: string }, me: string | undefined, now: Date): { readonly by: string; readonly when: string } {
  const at = new Date(draft.updatedAt);
  const day = dayWords(at, now);
  return { by: byWho(draft.updatedBy, me), when: `saved ${day === 'today' ? `today at ${timeOf(at)}` : day}` };
}

/** "Archived Apr 2, 2026 by Sam Whitaker". */
export function archivedWords(item: Pick<TemplateRegisterItem, 'archivedAt' | 'archivedBy'>, me: string | undefined, now: Date): string {
  return item.archivedAt && item.archivedBy ? `Archived ${whenWords(item.archivedAt, now)} by ${byWho(item.archivedBy, me)}` : 'Archived';
}

/** One version's records, as the register's tags show them. */
export interface VersionTag {
  readonly version: number;
  readonly count: number;
  readonly old: boolean;
  /** "5 systems on version 3", "2 systems on version 2, an older version". */
  readonly label: string;
}

/** The register's "Records by version": a tag per version, and what they add up to. */
export function versionTags(item: Pick<TemplateRegisterItem, 'currentVersion' | 'records' | 'appliesTo'>): { readonly tags: readonly VersionTag[]; readonly note: string } {
  if (item.currentVersion === 0) {
    return { tags: [], note: 'Not offered yet. Publish version 1 first.' };
  }

  const total = item.records.reduce((sum, r) => sum + r.records, 0);
  if (total === 0) {
    return { tags: [], note: 'No records' };
  }

  const older = item.records.filter((r) => r.version < item.currentVersion).reduce((sum, r) => sum + r.records, 0);
  const tags = item.records.map((r) => {
    const old = r.version < item.currentVersion;
    return { version: r.version, count: r.records, old, label: `${records(r.records, item.appliesTo)} on version ${r.version}${old ? ', an older version' : ''}` };
  });
  const note = older > 0 ? `${older} on an older version` : total === 1 ? 'All on the current version' : `All ${total} on the current version`;
  return { tags, note };
}

/** "Version 3, with a draft of version 4", "Not published yet, with a draft of version 1": the revision pair, said. */
export function revisionWords(current: number, draft: number | null): string {
  return `${current > 0 ? `Version ${current}` : 'Not published yet'}${draft !== null ? `, with a draft of version ${draft}` : ''}`;
}
