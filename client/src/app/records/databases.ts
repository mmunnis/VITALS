import type { RecordLink, RecordResponse } from '../api/types';
import { asArray, asRecord, member, text } from '../fields/values';
import { SEEDED_TEMPLATES, templateCode } from '../shared/template-codes';

/**
 * Database platforms on the record pages (spec 2 section 3a; the approved sample database-server.html). A database
 * server or cluster is a system on the Database server template; each of its databases is a component on the Database
 * template. Both are known by the seeded templates' fixed ids, or, where an administrator's own template took their
 * names before reference data version 2 arrived, by those names.
 */

export function isDatabaseServer(record: Pick<RecordResponse, 'kind' | 'templateId' | 'templateName'>): boolean {
  return record.kind === 'system' && (record.templateId.toLowerCase() === SEEDED_TEMPLATES.databaseServer || record.templateName === 'Database server');
}

export function isDatabase(templateId: string, templateName: string | undefined): boolean {
  return templateId.toLowerCase() === SEEDED_TEMPLATES.database || templateName === 'Database';
}

/** A record that needs a database: a system's class letter or a component's template code, its name and its system. */
export interface Dependent {
  readonly id: string;
  readonly kind: 'system' | 'component';
  readonly name: string;
  readonly key: string;
  readonly systemName: string | null;
  /** The note of the link that says so. */
  readonly note: string | null;
}

/** "Required by" links: other records that depend on this one (incoming depends-on links). */
export function dependents(links: readonly RecordLink[], recordId: string, templateName: (id: string) => string): Dependent[] {
  return links
    .filter((link) => link.recordId.toLowerCase() === recordId.toLowerCase() && link.direction === 'incoming' && link.linkTypeCode.toLowerCase() === 'depends-on')
    .map((link) => ({
      id: link.otherRecordId,
      kind: link.otherRecordKind,
      name: link.otherRecordName,
      key: link.otherRecordKind === 'system' ? (link.otherRecordClassCode ?? '–') : templateCode(link.otherRecordTemplateId, templateName(link.otherRecordTemplateId)),
      systemName: link.otherRecordSystemName,
      note: link.note,
    }));
}

/** A system that needs a database (directly, or through its components), and what it needs. */
export interface NeedingSystem {
  readonly id: string;
  readonly name: string;
  readonly classCode: string | null;
  /** The databases it needs ("Payroll database"). */
  readonly through: readonly string[];
  /** Its components that need them, when it doesn't itself ("Payroll export feed"). */
  readonly components: readonly string[];
}

/**
 * The systems that need a server's databases, or one database (spec 2 section 9: "Systems that need it" and "Required
 * by", gathered from the databases' reverse links): each dependent component counts for its system.
 */
export function needingSystems(links: readonly RecordLink[], databases: readonly { readonly id: string; readonly name: string }[]): NeedingSystem[] {
  const systems = new Map<string, { id: string; name: string; classCode: string | null; through: Set<string>; components: Set<string>; direct: boolean }>();
  for (const database of databases) {
    for (const link of links) {
      if (link.recordId.toLowerCase() !== database.id.toLowerCase() || link.direction !== 'incoming' || link.linkTypeCode.toLowerCase() !== 'depends-on') {
        continue;
      }

      const component = link.otherRecordKind === 'component';
      const id = component ? link.otherRecordSystemId : link.otherRecordId;
      const name = component ? link.otherRecordSystemName : link.otherRecordName;
      if (!id || !name) {
        continue;
      }

      const system = systems.get(id.toLowerCase()) ?? { id, name, classCode: link.otherRecordClassCode, through: new Set<string>(), components: new Set<string>(), direct: false };
      system.through.add(database.name);
      if (component) {
        system.components.add(link.otherRecordName);
      } else {
        system.direct = true;
      }

      systems.set(id.toLowerCase(), system);
    }
  }

  return [...systems.values()]
    .sort((a, b) => a.name.localeCompare(b.name))
    .map((s) => ({ id: s.id, name: s.name, classCode: s.classCode, through: [...s.through], components: [...s.components] }));
}

/** "the Payroll database", "the Payroll database and the Permits database". */
export function throughText(databases: readonly string[]): string {
  const named = databases.map((name) => `the ${name}`);
  return named.length <= 1 ? (named[0] ?? '') : `${named.slice(0, -1).join(', ')} and ${named.at(-1)}`;
}

/** An instance of a database server and its port, from the server's Instances table. */
export interface Instance {
  readonly name: string;
  readonly port: string | null;
}

export function instancesOf(server: Pick<RecordResponse, 'values'> | undefined): Instance[] {
  return asArray(server?.values['instances'])
    .map((row) => {
      const port = asRecord(row)?.['port'];
      return { name: member(row, 'instance'), port: typeof port === 'number' ? String(port) : text(port) };
    })
    .filter((row): row is Instance => row.name !== null);
}

/** "Instance MSSQLSERVER, port 1433": a database's instance on its server, with the port the server lists for it. */
export function instanceText(instance: string | null, server: Pick<RecordResponse, 'values'> | undefined): string | null {
  if (!instance) {
    return null;
  }

  const port = instancesOf(server).find((row) => row.name.toLowerCase() === instance.toLowerCase())?.port;
  return port ? `Instance ${instance}, port ${port}` : `Instance ${instance}`;
}

/** Where to connect to a database server: its generic host name, and the first instance it lists. */
export function connectTo(server: Pick<RecordResponse, 'values'>): { readonly host: string; readonly note: string } | null {
  const host = member(server.values, 'genericHostName');
  if (!host) {
    return null;
  }

  const first = instancesOf(server)[0];
  return { host, note: `Generic host name.${first ? ` Instance ${first.name}${first.port ? ` on port ${first.port}` : ''}.` : ''}` };
}

/** How many steps a rich-text procedure has: the items of its first numbered list, or null. */
export function stepsIn(html: unknown): number | null {
  if (typeof html !== 'string') {
    return null;
  }

  const list = /<ol>([\s\S]*?)<\/ol>/i.exec(html)?.[1];
  const count = list ? (list.match(/<li[\s>]/gi) ?? []).length : 0;
  return count > 0 ? count : null;
}

/** Runs `read` for each item, at most `size` at a time, and gives the results in the items' order. */
export async function inBatches<T, R>(items: readonly T[], size: number, read: (item: T) => Promise<R>): Promise<R[]> {
  const results: R[] = [];
  for (let start = 0; start < items.length; start += size) {
    results.push(...(await Promise.all(items.slice(start, start + size).map(read))));
  }

  return results;
}
