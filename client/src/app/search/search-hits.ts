import type { QuickHost, SearchHit } from '../api/types';
import { fileSize } from '../fields/types/attachment';
import { padNumber } from '../knowledge/knowledge-number';
import { formatMoment } from '../shared/dates';
import type { IconName } from '../shared/icon';
import { templateCode } from '../shared/template-codes';
import { type Run, markRuns, markText, onlyClose } from './search-text';

/** Where a hit opens: its record's page, at the entry or the attachments when it is one. */
export interface HitLink {
  readonly commands: readonly string[];
  readonly fragment: string | undefined;
}

/** A hit as the Search page and the quick results show it. */
export interface HitView {
  readonly hit: SearchHit;
  /** What it is: "Knowledge entry", "Server", "Attachment". */
  readonly tag: { readonly icon: IconName; readonly label: string };
  /** A knowledge entry's number, "0031". */
  readonly number: string | null;
  /** An attachment page's place: "Page" 3, "Sheet" Checklist, "Slide" 2. */
  readonly part: { readonly key: string; readonly value: string } | null;
  readonly title: readonly Run[];
  /** A host name, a file name or another value shown in the monospaced face. */
  readonly mono: boolean;
  /** Where it sits: "Harbor HR", "Payroll export feed", "Knowledge entry". */
  readonly where: readonly string[];
  /** Text before the snippet: "Also known as". */
  readonly lead: string | null;
  readonly snippet: readonly Run[];
  /**
   * The quick results' shorter line under the title: where a knowledge entry found by its title or number is and its
   * date ("Harbor HR › Payroll export feed · Sep 12, 2026"), what a file found by its name is ("PDF · 640 KB"), else
   * the text.
   */
  readonly short: readonly Run[];
  /** Every match is a close spelling of what was typed. */
  readonly close: boolean;
  /** How many of the query's terms matched, when it has two or more: "Both terms", "All 3 terms", "2 of 3 terms". */
  readonly terms: string | null;
  /** The reason, short (quick results: "Page 3") and in full ("In runbook.pdf, page 3"). */
  readonly why: string;
  readonly whyShort: string;
  readonly link: HitLink;
  /** What a screen reader hears for the hit as an option of the quick results. */
  readonly spoken: string;
}

/** The field types whose values are host names, addresses, file names and secrets' names: shown monospaced. */
const MONO_TYPES = new Set(['server', 'hostName', 'ipAddress', 'url', 'secret', 'certificate']);

/** What a field hit is, by its field's type. */
const FIELD_TAGS: Readonly<Record<string, { icon: IconName; label: string }>> = {
  server: { icon: 'server', label: 'Server' },
  hostName: { icon: 'server', label: 'Host name' },
  ipAddress: { icon: 'server', label: 'IP address' },
  url: { icon: 'server', label: 'URL' },
  contact: { icon: 'user', label: 'Contact' },
  secret: { icon: 'key', label: 'Secret' },
  certificate: { icon: 'cert', label: 'Certificate' },
  recordLink: { icon: 'link', label: 'Link' },
  externalReference: { icon: 'ext', label: 'Reference' },
};

/** A hit on one of a server's DNS aliases. */
const DNS_ALIAS: { icon: IconName; label: string } = { icon: 'server', label: 'DNS alias' };

const KIND_TAGS: Readonly<Record<SearchHit['kind'], { icon: IconName; label: string }>> = {
  system: { icon: 'systems', label: 'System' },
  component: { icon: 'layers', label: 'Component' },
  field: { icon: 'file', label: 'Field' },
  knowledgeEntry: { icon: 'book', label: 'Knowledge entry' },
  attachment: { icon: 'paper', label: 'Attachment' },
};

/** What a file is, for a hit on its name: what its extension says. */
const FILE_KINDS: Readonly<Record<string, string>> = {
  pdf: 'PDF',
  doc: 'Word document',
  docx: 'Word document',
  xls: 'Excel workbook',
  xlsx: 'Excel workbook',
  ppt: 'PowerPoint presentation',
  pptx: 'PowerPoint presentation',
  txt: 'Text file',
  log: 'Text file',
  csv: 'CSV file',
  md: 'Markdown file',
};

const PICTURES = new Set(['png', 'jpg', 'jpeg', 'gif', 'webp', 'bmp', 'tif', 'tiff']);

/** The API's reasons as the samples word them: "In short description", "In tags"; the rest as they are. */
const REASONS: Readonly<Record<string, string>> = { 'Short description': 'In short description', Tags: 'In tags' };

export function reasonOf(hit: SearchHit): string {
  return REASONS[hit.reason] ?? hit.reason;
}

/** A file name's extension, lower case ("pdf"), or "". */
export function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot > 0 ? fileName.slice(dot + 1).toLowerCase() : '';
}

/** What a file is by its extension: "PDF", "Excel workbook", "PNG image". */
export function fileKind(fileName: string): string {
  const extension = extensionOf(fileName);
  return PICTURES.has(extension) ? `${extension.toUpperCase()} image` : (FILE_KINDS[extension] ?? 'File');
}

/** What a file is and its size: "PDF · 640 KB". */
export function fileLine(fileName: string, sizeBytes: number): string {
  return `${fileKind(fileName)} · ${fileSize(sizeBytes)}`;
}

/** The terms a hit matched, when the query has two or more and the match isn't exact (that is "Listed first"). */
export function termsOf(hit: SearchHit): string | null {
  if (hit.exact || hit.termsTotal < 2) {
    return null;
  }

  return hit.termsMatched >= hit.termsTotal ? (hit.termsTotal === 2 ? 'Both terms' : `All ${hit.termsTotal} terms`) : `${hit.termsMatched} of ${hit.termsTotal} terms`;
}

/** Where a record sits: "Harbor HR", or "Harbor HR", "Payroll export feed" for a component (and its parent). */
export function placeOf(record: SearchHit['record']): string[] {
  if (record.kind === 'system') {
    return [record.name];
  }

  return [record.systemName, ...(record.parentComponentName ? [record.parentComponentName] : []), record.name];
}

/** The record page a hit opens, at the knowledge entry or the attachments. */
export function linkOf(hit: SearchHit): HitLink {
  const commands = [hit.record.kind === 'system' ? '/systems' : '/components', hit.record.id];
  if (hit.knowledge) {
    // The record page's anchor of an entry (records/knowledge-entries.ts, entryAnchor): "kb-0031".
    return { commands, fragment: hit.knowledge.displayNumber.toLowerCase() };
  }

  return { commands, fragment: hit.attachment ? 'sec-panel-attachments' : undefined };
}

/** An attachment page's place, by its file's kind: "Sheet" and its name, "Slide" 2, "Page" 3. */
function partOf(hit: SearchHit): { key: string; value: string } | null {
  const file = hit.attachment;
  if (!file || file.page === null) {
    return null;
  }

  if (file.pageName) {
    return { key: 'Sheet', value: file.pageName };
  }

  return { key: ['ppt', 'pptx'].includes(extensionOf(file.fileName)) ? 'Slide' : 'Page', value: String(file.page) };
}

/** Where a hit sits, as the result's line under its title says it; a host's environment last. */
function whereOf(hit: SearchHit): string[] {
  const record = hit.record;
  switch (hit.kind) {
    case 'system':
      return [
        ...(record.type ? [`${record.type} system`] : []),
        ...(record.classCode ? [`Class ${record.classCode}`] : []),
        record.owner ?? 'No owner set',
      ];
    case 'component':
      return [...placeOf(record).slice(0, -1), record.template ? `${record.template} component` : 'Component'];
    case 'knowledgeEntry':
      return [...placeOf(record), 'Knowledge entry'];
    case 'attachment':
      return [...placeOf(record), 'Attachments'];
    default:
      return [
        ...placeOf(record),
        ...(hit.field?.section && hit.field.section !== hit.title ? [hit.field.section] : []),
        ...(hit.host?.environment ? [hit.host.environment] : []),
      ];
  }
}

/** What a host is and where, in parts: "Server in" Harbor HR; "DNS alias of" sqlclus01-n1…, "a server in" SQLCLUS01; "DNS aliases of" SQLCLUS01. */
export interface HostWhat {
  readonly before: string;
  /** For a DNS alias, the server it points at. */
  readonly aliasOf: string | null;
  readonly place: readonly string[];
}

export function hostWhat(hit: SearchHit): HostWhat {
  const place = placeOf(hit.record);
  if (hit.host?.aliasOf) {
    return { before: 'DNS alias of', aliasOf: hit.host.aliasOf, place };
  }

  return { before: hit.field?.type === 'server' ? 'Server in' : `${hit.field?.label ?? 'Host'} of`, aliasOf: null, place };
}

/** "Server in Harbor HR", "DNS alias of sqlclus01-n1…, a server in SQLCLUS01". */
function whatText(what: HostWhat): string {
  return `${what.before} ${what.aliasOf ? `${what.aliasOf}, a server in ` : ''}${what.place.join(' › ')}`;
}

/** A host's environment, and its address when asked for: "Production", "10.20.6.30". */
function hostAfter(hit: SearchHit, withAddress: boolean): string[] {
  return [...(hit.host?.environment ? [hit.host.environment] : []), ...(withAddress && hit.host?.address ? [hit.host.address] : [])];
}

/** "Server in Harbor HR · Production · 10.20.6.30"; "DNS alias of sqlclus01-n1…, a server in SQLCLUS01 · Production". */
function hostLine(hit: SearchHit, withAddress: boolean): string {
  return [whatText(hostWhat(hit)), ...hostAfter(hit, withAddress)].join(' · ');
}

/** A hit on a host's name or address: the host it is about says what it is better than the matched text. */
function onHost(hit: SearchHit): boolean {
  return hit.host !== null && (hit.reason === 'Host name' || hit.reason === 'IP address');
}

/** The hit's text: the snippet, or what the record or entry is when the match was its name or title. */
function textOf(hit: SearchHit, query: string): { lead: string | null; runs: Run[]; matched: boolean } {
  const snippet = markRuns(hit.snippet, query);
  const onName = ['Name', 'KB title', 'KB number'].includes(hit.reason);
  if ((hit.kind === 'system' || hit.kind === 'component') && hit.reason === 'Alias') {
    return { lead: 'Also known as', runs: snippet, matched: false };
  }

  if (onName && hit.context) {
    return { lead: null, runs: markText(hit.context, query, snippet), matched: false };
  }

  if (hit.kind === 'attachment' && hit.reason === 'File name') {
    const picture = PICTURES.has(extensionOf(hit.title));
    const text = `${fileLine(hit.title, hit.attachment?.sizeBytes ?? 0)}${picture ? '. Pictures are found by their file name only.' : ''}`;
    return { lead: null, runs: [{ text, mark: false, close: false }], matched: false };
  }

  if (onHost(hit)) {
    return { lead: null, runs: markText(hostLine(hit, true), query), matched: false };
  }

  return { lead: null, runs: snippet, matched: !onName };
}

/** The quick results' line under a hit's title (see HitView.short). */
function shortOf(hit: SearchHit, runs: readonly Run[]): Run[] {
  const plain = (text: string): Run[] => [{ text, mark: false, close: false }];
  if (hit.kind === 'knowledgeEntry' && ['KB title', 'KB number'].includes(hit.reason)) {
    return plain(`${placeOf(hit.record).join(' › ')} · ${formatMoment(hit.date)}`);
  }

  if (hit.kind === 'attachment' && hit.reason === 'File name') {
    return plain(fileLine(hit.title, hit.attachment?.sizeBytes ?? 0));
  }

  return [...runs];
}

/** A hit, read for showing: its tag, title and place, its text with the matches marked, why it is here, and its link. */
export function hitView(hit: SearchHit, query: string): HitView {
  const snippet = markRuns(hit.snippet, query);
  // A hit on a DNS alias is about the alias: its name is the title.
  const title = markText(onHost(hit) ? hit.host!.name : hit.title, query, snippet);
  const text = textOf(hit, query);
  const part = partOf(hit);
  const tag =
    onHost(hit) && hit.host?.aliasOf ? DNS_ALIAS
    : hit.kind === 'field' ? (FIELD_TAGS[hit.field?.type ?? ''] ?? KIND_TAGS.field)
    : KIND_TAGS[hit.kind];
  const close = !hit.exact && onlyClose([...title, ...snippet]);
  const mono = hit.kind === 'attachment' || (hit.kind === 'field' && MONO_TYPES.has(hit.field?.type ?? '') && hit.title !== hit.field?.label);
  const why = reasonOf(hit);
  const whyShort = hit.kind === 'attachment' && part ? `${part.key} ${part.value}` : why;
  return {
    hit,
    tag,
    number: hit.knowledge ? padNumber(hit.knowledge.number) : null,
    part,
    title,
    mono,
    where: whereOf(hit),
    lead: text.lead,
    snippet: text.runs,
    short: shortOf(hit, text.runs),
    close,
    terms: termsOf(hit),
    why,
    whyShort,
    link: linkOf(hit),
    // Text that matched inside a body or a file is said too, as the sample's labels say it.
    spoken: spokenOf(hit, close) + (text.matched && (hit.kind !== 'field' || !mono) ? ` ${shortText(text.runs)}` : ''),
  };
}

/** Runs' text, at most about 120 characters. */
function shortText(runs: readonly Run[]): string {
  const text = runs.map((run) => run.text).join('').replace(/\s+/g, ' ').trim();
  return text.length <= 120 ? text : `${text.slice(0, 119).replace(/\s+\S*$/, '')}…`;
}

/** "Payroll export feed, component in Harbor HR. Matched: name." */
function spokenOf(hit: SearchHit, close: boolean): string {
  const record = hit.record;
  const where = placeOf(record).join(' › ');
  const what =
    hit.kind === 'system' ? `${hit.title}, class ${record.classCode ?? 'not set'} system`
    : hit.kind === 'component' ? `${hit.title}, ${(record.template ?? 'component').toLowerCase()} in ${placeOf(record).slice(0, -1).join(' › ')}`
    : hit.kind === 'knowledgeEntry' ? `${hit.knowledge?.displayNumber ?? ''} ${hit.title}, on ${where}`
    : hit.kind === 'attachment' ? `${hit.title}, attached to ${where}`
    : onHost(hit) ? `${hit.host!.name}, ${lowerFirst([whatText(hostWhat(hit)), ...hostAfter(hit, false)].join(', '))}`
    : `${hit.title}, in ${where}`;
  return `${what}. Matched: ${hit.exact ? 'exact ' : ''}${reasonOf(hit).toLowerCase()}${close ? ', close spelling' : ''}.`;
}

/** The plate a quick result starts with: a class letter, a template's code, a KB number, a file type or a server. */
export type KeyPlate =
  | { readonly kind: 'sys'; readonly text: string }
  | { readonly kind: 'comp'; readonly text: string }
  | { readonly kind: 'kb'; readonly text: string }
  | { readonly kind: 'file'; readonly text: string; readonly picture: boolean }
  | { readonly kind: 'host'; readonly text: '' };

export function keyPlate(hit: SearchHit, host = false): KeyPlate {
  if (host) {
    return { kind: 'host', text: '' };
  }

  switch (hit.kind) {
    case 'knowledgeEntry':
      return { kind: 'kb', text: padNumber(hit.knowledge?.number ?? 0) };
    case 'attachment': {
      const extension = extensionOf(hit.title);
      return { kind: 'file', text: extension.slice(0, 4) || 'file', picture: PICTURES.has(extension) };
    }
    case 'system':
      return { kind: 'sys', text: hit.record.classCode ?? '–' };
    default:
      return { kind: 'comp', text: templateCode(hit.record.templateId, hit.record.template ?? '') };
  }
}

/** "Server in …" is "server in …" inside a sentence; "DNS alias of …" keeps its capitals. */
function lowerFirst(text: string): string {
  return /^[A-Z][a-z]/.test(text) ? text.charAt(0).toLowerCase() + text.slice(1) : text;
}

/**
 * A quick result's host row: the host with its start marked, what it is and where ("Server in Harbor HR", "DNS alias
 * of sqlclus01-n1…, a server in SQLCLUS01"), and after that its environment, and its address when that matched.
 */
export interface HostView extends HostWhat {
  readonly host: readonly Run[];
  /** "Production", "10.20.6.30". */
  readonly after: readonly string[];
  /** "hrsql-p01.corp.riverton.example, server in Harbor HR › Payroll export feed, Production. Matched: exact host name." */
  readonly spoken: string;
}

export function hostView(found: QuickHost, query: string): HostView {
  const hit = found.hit;
  const what = hostWhat(hit);
  const after = hostAfter(hit, hit.reason === 'IP address');
  return {
    ...what,
    host: markRuns(hit.snippet, query),
    after,
    spoken: `${found.host}, ${lowerFirst([whatText(what), ...after].join(', '))}. Matched: ${hit.exact ? 'exact ' : ''}${reasonOf(hit).toLowerCase()}.`,
  };
}
