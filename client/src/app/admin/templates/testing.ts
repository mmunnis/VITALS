import type { NewerVersion, PublishedField, TemplateDefinition, TemplateDraft, TemplateEditor, TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem, TemplateReview } from '../../api/types';
import { SEEDED_TEMPLATES } from '../../shared/template-codes';
import { at } from '../testing';

/** A template as the register lists it: Vended System, version 3 published by Sam Whitaker, used by 5 + 2 systems. */
export function registerItem(overrides: Partial<TemplateRegisterItem> = {}): TemplateRegisterItem {
  return {
    id: SEEDED_TEMPLATES.vendedSystem,
    name: 'Vended System',
    appliesTo: 'system',
    description: 'A system a vendor builds and supports: vendor, contract and license details.',
    currentVersion: 3,
    publishedAt: at(6, 12, 9, 0),
    publishedBy: 'Sam Whitaker',
    isArchived: false,
    archivedAt: null,
    archivedBy: null,
    records: [
      { version: 3, records: 5 },
      { version: 2, records: 2 },
    ],
    draft: null,
    ...overrides,
  };
}

/** The templates sample's register: three system templates and four component templates, and Network Appliance archived. */
export const REGISTER: TemplateRegister = {
  active: 7,
  archived: 1,
  items: [
    registerItem({ id: SEEDED_TEMPLATES.databaseServer, name: 'Database server', description: 'A database server or cluster that other systems share.', currentVersion: 1, publishedAt: at(5, 20), publishedBy: 'Marcus Lee', records: [{ version: 1, records: 1 }] }),
    registerItem({ id: SEEDED_TEMPLATES.developedSystem, name: 'Developed System', description: 'A system the county builds and runs.', currentVersion: 2, publishedAt: at(3, 3), publishedBy: 'Marcus Lee', records: [{ version: 2, records: 4 }] }),
    registerItem({ id: 't-net', name: 'Network Appliance', description: 'Firewalls, load balancers and switches.', currentVersion: 1, publishedAt: at(2, 9), isArchived: true, archivedAt: at(4, 2), archivedBy: 'Sam Whitaker', records: [] }),
    registerItem({ draft: { baseVersion: 3, createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' } }),
    registerItem({ id: SEEDED_TEMPLATES.database, name: 'Database', appliesTo: 'component', description: 'One database on a database server.', currentVersion: 1, publishedAt: at(5, 20), publishedBy: 'Marcus Lee', records: [{ version: 1, records: 3 }] }),
    registerItem({ id: SEEDED_TEMPLATES.integration, name: 'Integration', appliesTo: 'component', description: 'A connection to another product.', currentVersion: 1, publishedAt: at(1, 14, 9, 0, 2025), publishedBy: 'System', records: [{ version: 1, records: 2 }] }),
    registerItem({
      id: SEEDED_TEMPLATES.interface,
      name: 'Interface',
      appliesTo: 'component',
      description: 'A feed or file transfer between two systems.',
      currentVersion: 1,
      publishedAt: at(1, 14, 9, 0, 2025),
      publishedBy: 'System',
      records: [{ version: 1, records: 3 }],
      draft: { baseVersion: 1, createdAt: at(9, 30, 10, 0), createdBy: 'Sam Whitaker', updatedAt: at(9, 30, 11, 0), updatedBy: 'Sam Whitaker' },
    }),
    registerItem({ id: SEEDED_TEMPLATES.scheduledJob, name: 'Scheduled Job', appliesTo: 'component', description: 'A job that runs on a schedule.', currentVersion: 1, publishedAt: at(1, 14, 9, 0, 2025), publishedBy: 'System', records: [{ version: 1, records: 2 }] }),
  ],
};

/** A record made with a template: Courtroom Recording, a class A system on version 2. */
export function templateRecord(overrides: Partial<TemplateRecord> = {}): TemplateRecord {
  return {
    id: 'r-courtroom',
    kind: 'system',
    name: 'Courtroom Recording',
    classCode: 'A',
    ownerName: 'Ana Okafor',
    system: null,
    templateVersion: 2,
    updatedAt: at(7, 10),
    updatedBy: 'Ana Okafor',
    ...overrides,
  };
}

/** A page of records made with a template. */
export function templateRecords(items: TemplateRecord[], overrides: Partial<TemplateRecords> = {}): TemplateRecords {
  return { items, total: items.length, page: 1, pageSize: 25, allRecords: items.length, onOlderVersions: items.filter((r) => r.templateVersion < 3).length, currentVersion: 3, ...overrides };
}

type Section = TemplateDefinition['sections'][number];
type Field = TemplateDefinition['fields'][number];

/** A section of a definition. */
export function section(key: string, title: string, order: number): Section {
  return { key, title, order };
}

/** A field of a definition (text in Vendor unless said). */
export function field(key: string, label: string, overrides: Partial<Field> = {}): Field {
  return { key, section: 'vendor', label, type: 'text', settings: null, help: null, required: false, order: 10, pinned: false, ...overrides };
}

/** The core sections and fields, as the server fills them in. */
export const CORE: TemplateDefinition = {
  sections: [section('overview', 'Overview', 10), section('environments', 'Environments', 20), section('supportContacts', 'Support contacts', 30)],
  fields: [
    field('longDescription', 'Long description', { section: 'overview', type: 'richText' }),
    field('environments', 'Servers', { section: 'environments', type: 'list', settings: { itemType: 'server' } }),
    field('supportContacts', 'Support contacts', { section: 'supportContacts', type: 'list', settings: { itemType: 'contact' } }),
  ],
};

/** Vended System's version 3 (the editor sample's, shortened): Vendor and License and contract after the core sections. */
export const V3: TemplateDefinition = {
  sections: [...CORE.sections, section('vendor', 'Vendor', 40), section('license', 'License and contract', 50)],
  fields: [
    ...CORE.fields,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation notes', { order: 20, settings: { multiline: true } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0 } }),
    field('licenseNotes', 'Notes', { section: 'license', order: 20 }),
  ],
};

/** The draft of version 4: Escalation notes renamed, License count's range set, Notes removed, Escalation contacts added. */
export const V4_DRAFT: TemplateDefinition = {
  sections: V3.sections,
  fields: [
    ...CORE.fields,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation path', { order: 20, settings: { multiline: true, maxLength: 500 } }),
    field('escalationContacts', 'Escalation contacts', { order: 30, type: 'list', settings: { itemType: 'contact' } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0, max: 50000 } }),
  ],
};

/** The fields versions 1 to 3 fixed. */
export const PUBLISHED: PublishedField[] = [
  { key: 'environments', type: 'list', itemType: 'server', since: 1 },
  { key: 'escalationNotes', type: 'text', itemType: null, since: 1 },
  { key: 'licenseCount', type: 'number', itemType: null, since: 1 },
  { key: 'licenseNotes', type: 'text', itemType: null, since: 1 },
  { key: 'longDescription', type: 'richText', itemType: null, since: 1 },
  { key: 'supportContacts', type: 'list', itemType: 'contact', since: 1 },
  { key: 'vendorName', type: 'text', itemType: null, since: 1 },
];

/** Vended System's editor: version 3, with Marcus Lee's draft of version 4 (or, `draft: null`, none). */
export function editorOf(overrides: { draft?: TemplateDefinition | null; problems?: TemplateDraft['problems']; stamp?: string; template?: Partial<TemplateRegisterItem> } = {}): TemplateEditor {
  const draft = overrides.draft === undefined ? V4_DRAFT : overrides.draft;
  return {
    template: registerItem({
      draft: draft ? { baseVersion: 3, createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' } : null,
      ...overrides.template,
    }),
    draft: draft
      ? { baseVersion: 3, concurrencyStamp: overrides.stamp ?? 'stamp-1', ...draft, problems: overrides.problems ?? [], createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' }
      : null,
    baseVersion: 3,
    base: V3,
    publishedFields: PUBLISHED,
  };
}

/** Version 3 as the publish sample reviews it: Renewal date in Vendor, and Notes in License and contract. */
export const REVIEW_BASE: TemplateDefinition = {
  sections: V3.sections,
  fields: [
    ...CORE.fields,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation notes', { order: 20 }),
    field('renewalDate', 'Renewal date', { order: 30, type: 'date', settings: { watch: true } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0 } }),
    field('licenseNotes', 'Notes', { section: 'license', order: 20 }),
  ],
};

/** The publish sample's draft of version 4: four fields added (two in a new section, Operations), Notes removed, four changed. */
export const REVIEW_DRAFT: TemplateDefinition = {
  sections: [...V3.sections, section('operations', 'Operations', 60)],
  fields: [
    CORE.fields[0]!,
    field('environments', 'Servers', { section: 'environments', type: 'list', settings: { itemType: 'server', itemSettings: { columns: ['host', 'aliases', 'ips', 'role', 'environment', 'url', 'notes'] } } }),
    CORE.fields[2]!,
    field('vendorName', 'Vendor name'),
    field('escalationNotes', 'Escalation path', { order: 20, help: 'The order to escalate in, and who decides.', settings: { maxLength: 500 } }),
    field('escalationContacts', 'Escalation contacts', { order: 30, type: 'list', settings: { itemType: 'contact' } }),
    field('licenseCount', 'License count', { section: 'license', type: 'number', settings: { min: 0, max: 50000 } }),
    field('renewalDate', 'Renewal date', { section: 'license', order: 20, type: 'date', settings: { watch: true } }),
    field('licenseEntitlements', 'License entitlements', {
      section: 'license',
      order: 30,
      type: 'table',
      settings: { columns: [{ key: 'module', label: 'Module', type: 'text' }, { key: 'seats', label: 'Seats', type: 'number' }, { key: 'renews', label: 'Renews', type: 'date' }] },
    }),
    field('maintenanceWindow', 'Maintenance window', { section: 'operations', pinned: true, settings: { maxLength: 120 } }),
    field('signInProvider', 'Sign-in provider', { section: 'operations', order: 20, type: 'recordLink', settings: { linkTypes: ['depends-on', 'integrates-with'] } }),
  ],
};

/** Sam Whitaker's version 4, published since the draft was started from version 3: Data classification added, License count's help. */
export const SAMS_V4: NewerVersion = {
  version: 4,
  publishedAt: at(10, 3, 14, 20),
  publishedBy: 'Sam Whitaker',
  definition: {
    sections: REVIEW_BASE.sections,
    fields: [
      ...REVIEW_BASE.fields.map((f) => (f.key === 'licenseCount' ? { ...f, help: 'Named users. Count shared kiosk accounts once.' } : f)),
      field('dataClassification', 'Data classification', { section: 'overview', order: 20 }),
    ],
  },
  notes: [
    { key: 'licenseCount', isSection: false, change: 'changed', theirParts: ['help'], kept: [], keptAll: false },
    { key: 'dataClassification', isSection: false, change: 'added', theirParts: [], kept: [], keptAll: false },
  ],
};

/** The publish review of Marcus Lee's draft of Vended System version 4, with what it does to the 7 systems. */
export function reviewOf(overrides: Partial<TemplateReview> = {}): TemplateReview {
  const record = (id: string, name: string) => ({ id, kind: 'system' as const, name, systemName: null });
  return {
    template: registerItem({ draft: { baseVersion: 3, createdAt: at(10, 1, 9, 0), createdBy: 'Marcus Lee', updatedAt: at(10, 3, 14, 30), updatedBy: 'Marcus Lee' } }),
    fromVersion: 3,
    toVersion: 4,
    base: REVIEW_BASE,
    draft: REVIEW_DRAFT,
    concurrencyStamp: 'stamp-1',
    problems: [],
    fields: [
      { key: 'escalationNotes', withValue: [], withValueCount: 0, ownFields: [], ownFieldCount: 0, problems: [{ record: record('r-courtroom', 'Courtroom Recording'), message: 'Use at most 500 characters.' }], problemCount: 1 },
      { key: 'maintenanceWindow', withValue: [], withValueCount: 0, ownFields: [{ record: record('r-harbor', 'Harbor HR'), sameShape: true, value: 'Sundays 02:00–04:00 Central (vendor-managed)' }], ownFieldCount: 1, problems: [], problemCount: 0 },
      { key: 'licenseNotes', withValue: [record('r-harbor', 'Harbor HR'), record('r-keystone', 'Keystone Access')], withValueCount: 2, ownFields: [], ownFieldCount: 0, problems: [], problemCount: 0 },
    ],
    newer: null,
    ...overrides,
  };
}
