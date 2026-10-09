/**
 * The field types as the template editor names them (Vitals.Core's DisplayName and Description, and the "Add field"
 * tiles' codes), in the tiles' order; how a list of each reads; which can be a table's column; and a server's parts.
 */
export interface FieldKind {
  readonly key: string;
  readonly name: string;
  readonly code: string;
  readonly description: string;
  /** "contacts": a list of them. */
  readonly plural: string;
  /** It can be a table's column (one value each). */
  readonly scalar: boolean;
}

export const FIELD_KINDS: readonly FieldKind[] = [
  { key: 'text', name: 'Text', code: 'TXT', description: 'Plain text, on one line or several.', plural: 'text items', scalar: true },
  { key: 'richText', name: 'Rich text', code: 'RTF', description: 'Formatted notes and procedures with headings, lists, links, code and tables.', plural: 'rich text items', scalar: false },
  { key: 'number', name: 'Number', code: 'NUM', description: 'A whole or decimal number, with optional limits.', plural: 'numbers', scalar: true },
  { key: 'date', name: 'Date', code: 'DATE', description: 'A calendar date. Watched dates appear on the dashboard and in reminders.', plural: 'dates', scalar: true },
  { key: 'checkbox', name: 'Checkbox', code: 'Y/N', description: 'A yes-or-no value.', plural: 'checkboxes', scalar: true },
  { key: 'url', name: 'Link', code: 'URL', description: 'A web address with an optional label.', plural: 'links', scalar: true },
  { key: 'ipAddress', name: 'IP address', code: 'IP', description: 'An IPv4 or IPv6 address.', plural: 'IP addresses', scalar: true },
  { key: 'hostName', name: 'Host name', code: 'HOST', description: 'A server or DNS name, such as app01.corp.example.org.', plural: 'host names', scalar: true },
  { key: 'contact', name: 'Contact', code: 'CON', description: 'A person or team with role, phone, email, directory link and whether they are internal.', plural: 'contacts', scalar: false },
  { key: 'server', name: 'Server', code: 'SRV', description: 'A host with its DNS aliases, platform, IP addresses, role, environment, URL and notes.', plural: 'servers', scalar: false },
  { key: 'secret', name: 'Secret', code: 'SEC', description: 'A password, key or token: where it is used, where it lives and when it expires.', plural: 'secrets', scalar: false },
  { key: 'certificate', name: 'Certificate', code: 'CERT', description: 'A TLS or signing certificate: subject, issuer, thumbprint, where it is installed and when it expires.', plural: 'certificates', scalar: false },
  { key: 'attachment', name: 'Attachment', code: 'FILE', description: 'Files such as diagrams, PDFs and images. Images show inline.', plural: 'attachments', scalar: false },
  { key: 'list', name: 'List', code: 'LIST', description: 'A repeating list of one kind of value, such as servers or contacts.', plural: 'lists', scalar: false },
  { key: 'table', name: 'Table', code: 'TBL', description: 'Rows with typed columns, such as a table of ports.', plural: 'tables', scalar: false },
  { key: 'recordLink', name: 'Link to a system', code: 'LINK', description: 'A reference to another system or component in VITALS.', plural: 'links to systems', scalar: false },
  { key: 'externalReference', name: 'External reference', code: 'REF', description: 'An ID in another system, such as a ServiceNow configuration item.', plural: 'external references', scalar: true },
];

/** A type by its key; one this version doesn't know is named by its key. */
export function kindOf(type: string): FieldKind {
  return FIELD_KINDS.find((kind) => kind.key === type) ?? { key: type, name: type || 'No type', code: (type || '?').slice(0, 4).toUpperCase(), description: '', plural: `${type} items`, scalar: false };
}

/** What a list's items can be: anything but lists and tables. */
export const ITEM_KINDS: readonly FieldKind[] = FIELD_KINDS.filter((kind) => kind.key !== 'list' && kind.key !== 'table');

/** What a table's columns can be. */
export const COLUMN_KINDS: readonly FieldKind[] = FIELD_KINDS.filter((kind) => kind.scalar);

/** "List of contacts", "Text": a field's type as its row says it. */
export function typeWords(type: string, settings: Readonly<Record<string, unknown>> | null | undefined): string {
  const item = type === 'list' ? settings?.['itemType'] : undefined;
  return typeof item === 'string' && item ? `List of ${kindOf(item).plural}` : kindOf(type).name;
}

/** A server's parts (ServerFieldType.Columns), in the app's words, with what each is for. */
export const SERVER_COLUMNS: readonly { readonly key: string; readonly name: string; readonly hint: string }[] = [
  { key: 'host', name: 'Host name', hint: 'Always shown' },
  { key: 'aliases', name: 'DNS aliases', hint: 'Other names for it' },
  { key: 'platform', name: 'Platform', hint: 'Physical or virtual' },
  { key: 'ips', name: 'IP addresses', hint: 'One or more' },
  { key: 'role', name: 'Role', hint: 'What it does here' },
  { key: 'environment', name: 'Environment', hint: 'From the Environments list' },
  { key: 'url', name: 'URL', hint: 'Where people open it' },
  { key: 'notes', name: 'Notes', hint: 'Anything else' },
];

/** The columns a server shows when its field doesn't say (ServerFieldType.DefaultColumns). */
export const DEFAULT_SERVER_COLUMNS: readonly string[] = ['host', 'ips', 'role', 'environment', 'url', 'notes'];
