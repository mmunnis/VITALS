import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import type { KnowledgeEntry, LayoutField, LayoutSection, RecordLink, RecordResponse } from '../api/types';
import { provideFieldTypes } from '../fields/field-types';
import { CLOCK } from '../shared/dates';
import { LookupsService } from '../shared/lookups.service';
import { OrganizationService } from '../shared/organization.service';
import { RecordNames } from '../shared/record-names.service';
import { TemplatesService } from '../shared/templates.service';
import { UploadLimitsService } from './attachments/uploads';
import { RecordPage } from './record-page';

/** Record-page test data, shaped as the API sends it and told as the content brief tells it (today is 2026-10-03). */

export const HARBOR_ID = '0199b1a0-0000-7000-8000-0000000000aa';
export const FEED_ID = '0199b1a0-0000-7000-8000-0000000000bb';
export const SFTP_SECRET_ID = '5eed0000-0000-7000-8000-0000000000a1';

export function field(key: string, section: string, label: string, type: string, extra: Partial<LayoutField> = {}): LayoutField {
  return { key, section, label, type, settings: null, help: null, required: false, order: 10, pinned: false, source: 'template', ...extra };
}

export function section(key: string, title: string, fields: LayoutField[], extra: Partial<LayoutSection> = {}): LayoutSection {
  return { key, title, order: 10, source: 'template', fields, ...extra };
}

export function record(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return {
    id: HARBOR_ID,
    kind: 'system',
    systemId: null,
    systemName: null,
    parentComponentId: null,
    sortOrder: 0,
    name: 'Harbor HR',
    shortDescription: 'Cloud HR and payroll platform used by all 1,900 county employees.',
    aliases: ['HRIS', 'Harbor'],
    typeCode: 'Vended',
    classCode: 'A',
    ownerName: 'Dana Whitfield',
    ownerEmail: 'dana.whitfield@riverton.example',
    templateId: 't-vended',
    templateName: 'Vended System',
    templateVersion: 1,
    templateCurrentVersion: 1,
    layout: [],
    values: {},
    extraSections: [],
    extraFields: [],
    pinnedFields: [],
    missingRequired: [],
    lastReviewedAt: '2026-08-23T15:00:00Z',
    lastReviewedBy: 'Dana Whitfield',
    nextReviewDue: '2026-11-21',
    isArchived: false,
    createdAt: '2026-09-02T15:00:00Z',
    createdBy: 'Marcus Lee',
    updatedAt: '2026-09-30T15:00:00Z',
    updatedBy: 'Marcus Lee',
    components: [],
    knowledgeEntryCount: 0,
    knowledgeEntryCountWithComponents: 0,
    expiring: [],
    concurrencyStamp: 'stamp',
    ...overrides,
  };
}

/** Harbor HR, much as the sample data has it. */
export function harbor(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return record({
    layout: [
      section('overview', 'Overview', [
        field('serviceNowCi', 'overview', 'ServiceNow CI', 'externalReference', { pinned: true, order: 5 }),
        field('longDescription', 'overview', 'Long description', 'richText'),
      ]),
      section('environments', 'Environments', [field('environments', 'environments', 'Servers', 'list', { settings: { itemType: 'server' } })]),
      section('supportContacts', 'Support contacts', [field('supportContacts', 'supportContacts', 'Support contacts', 'list', { settings: { itemType: 'contact' } })]),
      section('vendor', 'Vendor', [
        field('vendorName', 'vendor', 'Vendor name', 'text'),
        field('contractNumber', 'vendor', 'Contract number', 'text'),
        field('renewalDate', 'vendor', 'Renewal date', 'date', { settings: { watch: true } }),
      ]),
      section('license', 'License and contract', [field('licenseCount', 'license', 'License count', 'number')]),
      section('certificatesAndSecrets', 'Certificates and secrets', [
        field('certificates', 'certificatesAndSecrets', 'Certificates', 'list', { settings: { itemType: 'certificate' } }),
        field('secrets', 'certificatesAndSecrets', 'Secrets', 'list', { settings: { itemType: 'secret' } }),
      ]),
      section('operations', 'Operations', [field('maintenanceWindow', 'operations', 'Maintenance window', 'text', { source: 'record' })], { source: 'record' }),
    ],
    values: {
      serviceNowCi: { id: 'x1', source: 'ServiceNow CI', externalId: 'CI0004127', name: 'Harbor HR Production' },
      longDescription: '<p>Northwind hosts the application.</p>',
      environments: [
        { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App', environment: 'Production', url: 'https://harbor.riverton.example' },
        { id: 's2', host: 'hrapp-i01.corp.riverton.example', ips: ['10.30.4.11'], role: 'All roles', environment: 'Integration', url: 'https://harbor-int.riverton.example' },
      ],
      supportContacts: [
        { id: 'c1', name: 'HRIS Team', role: 'Primary support (team)', phone: 'x4400', email: 'hris@riverton.example', isInternal: true },
        { id: 'c2', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412', isInternal: true },
      ],
      vendorName: 'Northwind Cloud Systems',
      contractNumber: '  ',
      certificates: [{ id: 'k1', subject: 'harbor.riverton.example', expiresOn: '2026-10-15' }],
      secrets: [],
      maintenanceWindow: 'Sundays 02:00–04:00 Central',
    },
    pinnedFields: ['serviceNowCi'],
    components: [
      { id: FEED_ID, parentComponentId: null, name: 'Payroll export feed', shortDescription: 'Sends the payroll file to the bank.', typeCode: 'Developed', templateId: 't-interface', sortOrder: 0, nextReviewDue: '2027-01-01', isArchived: false, children: [] },
    ],
    expiring: [
      { recordId: HARBOR_ID, recordName: 'Harbor HR', fieldKey: 'certificates', itemId: 'k1', kind: 'certificate', name: 'harbor.riverton.example', expiresOn: '2026-10-15' },
      { recordId: FEED_ID, recordName: 'Payroll export feed', fieldKey: 'secrets', itemId: SFTP_SECRET_ID, kind: 'secret', name: 'svc_harbor_sftp', expiresOn: '2026-10-31' },
      { recordId: HARBOR_ID, recordName: 'Harbor HR', fieldKey: 'renewalDate', itemId: null, kind: 'date', name: 'Renewal date', expiresOn: '2026-10-20' },
      { recordId: HARBOR_ID, recordName: 'Harbor HR', fieldKey: 'secrets', itemId: 'a2', kind: 'secret', name: 'Northwind API client secret', expiresOn: '2027-02-14' },
    ],
    ...overrides,
  });
}

/** The Payroll export feed: no owner or contacts of its own, and the stored sample secret. */
export function feed(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return record({
    id: FEED_ID,
    kind: 'component',
    systemId: HARBOR_ID,
    systemName: 'Harbor HR',
    name: 'Payroll export feed',
    shortDescription: 'Sends the payroll file from Harbor HR to the bank every night.',
    aliases: [],
    typeCode: 'Developed',
    classCode: null,
    ownerName: null,
    ownerEmail: null,
    templateId: 't-interface',
    templateName: 'Interface',
    lastReviewedAt: null,
    lastReviewedBy: null,
    nextReviewDue: '2026-12-01',
    layout: [
      section('overview', 'Overview', [field('longDescription', 'overview', 'Long description', 'richText')]),
      section('supportContacts', 'Support contacts', [field('supportContacts', 'supportContacts', 'Support contacts', 'list', { settings: { itemType: 'contact' } })]),
      section('interface', 'Interface', [field('protocol', 'interface', 'Protocol', 'text'), field('endpointHost', 'interface', 'Endpoint host', 'hostName')]),
      section('certificatesAndSecrets', 'Certificates and secrets', [field('secrets', 'certificatesAndSecrets', 'Secrets', 'list', { settings: { itemType: 'secret' } })]),
    ],
    values: {
      longDescription: '<p>Exports the closed payroll and sends it to the bank over SFTP.</p>',
      protocol: 'SFTP',
      endpointHost: 'sftp.northwind.example',
      secrets: [{ id: SFTP_SECRET_ID, name: 'svc_harbor_sftp', usedBy: 'Payroll export feed', location: 'kv/apps/harbor/sftp', expiresOn: '2026-10-31', hasStoredValue: true }],
    },
    expiring: [{ recordId: FEED_ID, recordName: 'Payroll export feed', fieldKey: 'secrets', itemId: SFTP_SECRET_ID, kind: 'secret', name: 'svc_harbor_sftp', expiresOn: '2026-10-31' }],
    ...overrides,
  });
}

export function entry(number: number, title: string, recordId = HARBOR_ID, recordName = 'Harbor HR', overrides: Partial<KnowledgeEntry> = {}): KnowledgeEntry {
  return {
    id: `kb-id-${number}`,
    number,
    displayNumber: `KB-${String(number).padStart(4, '0')}`,
    recordId,
    recordName,
    recordKind: recordId === HARBOR_ID ? 'system' : 'component',
    title,
    symptoms: null,
    cause: '<p>Clock drift.</p>',
    solution: '<p>Run <code>w32tm /resync</code>.</p>',
    tags: [],
    createdAt: '2026-08-02T15:00:00Z',
    createdBy: 'Dana Whitfield',
    updatedAt: '2026-08-02T15:00:00Z',
    updatedBy: 'Dana Whitfield',
    concurrencyStamp: 'kb-stamp',
    ...overrides,
  };
}

export const HARBOR_ENTRIES: KnowledgeEntry[] = [
  entry(31, 'Payroll export fails with SFTP timeout', FEED_ID, 'Payroll export feed', { createdAt: '2026-09-12T15:00:00Z', tags: ['sftp', 'firewall'], symptoms: '<p>The bank reports a missing file.</p>' }),
  entry(27, 'Users stuck in a “Session expired” loop after sign-in'),
  entry(24, 'Timecards missing for new hires', undefined, undefined, { createdAt: '2026-06-20T15:00:00Z' }),
  entry(19, 'Benefits page loads blank in Edge', undefined, undefined, { createdAt: '2026-04-08T15:00:00Z' }),
];

/** A link as Harbor HR sees it (the other record is a system unless the overrides say otherwise). */
export function link(overrides: Partial<RecordLink> & Pick<RecordLink, 'id' | 'otherRecordId' | 'otherRecordName'>): RecordLink {
  return {
    recordId: HARBOR_ID,
    direction: 'outgoing',
    otherRecordKind: 'system',
    otherRecordIsArchived: false,
    otherRecordSystemId: null,
    otherRecordSystemName: null,
    otherRecordClassCode: 'C',
    otherRecordTemplateId: 't-vended',
    linkTypeCode: 'depends-on',
    label: 'Depends on',
    note: null,
    ...overrides,
  };
}

export const HARBOR_LINKS: RecordLink[] = [
  link({ id: 'l1', otherRecordId: 'erp', otherRecordName: 'Riverton ERP', note: 'The roster sync reads the ERP.' }),
  link({ id: 'l2', direction: 'incoming', otherRecordId: 'pt', otherRecordName: 'PeopleTrack', otherRecordIsArchived: true, linkTypeCode: 'replaced-by', label: 'Replaces' }),
];

export const SQL_ID = '0199b1a0-0000-7000-8000-0000000000cc';
export const PAYROLL_DB_ID = '0199b1a0-0000-7000-8000-0000000000dd';
export const DATABASE_SERVER_TEMPLATE = '5eed0000-0000-7000-8000-000000000006';
export const DATABASE_TEMPLATE = '5eed0000-0000-7000-8000-000000000007';

/** SQLCLUS01, much as the sample data has it: a two-node cluster holding the Payroll database. */
export function sqlclus01(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return record({
    id: SQL_ID,
    name: 'SQLCLUS01',
    aliases: ['Production SQL cluster'],
    shortDescription: 'Two-node SQL Server cluster.',
    typeCode: 'Infrastructure',
    ownerName: 'Nadia Kerr',
    ownerEmail: 'nadia.kerr@riverton.example',
    templateId: DATABASE_SERVER_TEMPLATE,
    templateName: 'Database server',
    layout: [
      section('overview', 'Overview', [field('longDescription', 'overview', 'Long description', 'richText')]),
      section('databaseServer', 'Database server', [
        field('clustered', 'databaseServer', 'Clustered', 'checkbox', { pinned: true }),
        field('genericHostName', 'databaseServer', 'Generic host name', 'hostName', { pinned: true }),
        field('instances', 'databaseServer', 'Instances', 'table', { settings: { columns: [{ key: 'instance', label: 'Instance', type: 'text' }, { key: 'port', label: 'Port', type: 'text' }] } }),
      ]),
      section('environments', 'Environments', [field('environments', 'environments', 'Servers', 'list', { settings: { itemType: 'server', itemSettings: { columns: ['host', 'aliases', 'platform', 'environment'] } } })]),
      section('supportContacts', 'Support contacts', [field('supportContacts', 'supportContacts', 'Support contacts', 'list', { settings: { itemType: 'contact' } })]),
    ],
    values: {
      longDescription: '<p>Applications connect to the generic host name.</p>',
      clustered: true,
      genericHostName: 'sqlclus01.corp.riverton.example',
      instances: [{ id: 'i1', instance: 'MSSQLSERVER', port: '1433' }],
      environments: [{ id: 'n1', host: 'sqlclus01-n1.corp.riverton.example', aliases: ['hrsql-p02.corp.riverton.example'], platform: 'virtual', environment: 'Production' }],
      supportContacts: [{ id: 'c1', name: 'DBA Team', role: 'Primary support (team)', phone: 'x4700', isInternal: true }],
    },
    pinnedFields: ['clustered', 'genericHostName'],
    components: [
      { id: PAYROLL_DB_ID, parentComponentId: null, name: 'Payroll database', shortDescription: 'Pay runs for Harbor HR.', typeCode: 'Infrastructure', templateId: DATABASE_TEMPLATE, sortOrder: 0, nextReviewDue: '2027-01-01', isArchived: false, children: [] },
    ],
    expiring: [{ recordId: SQL_ID, recordName: 'SQLCLUS01', fieldKey: 'certificates', itemId: 'k1', kind: 'certificate', name: 'sqlclus01.corp.riverton.example', expiresOn: '2026-11-20' }],
    ...overrides,
  });
}

/** The Payroll database on SQLCLUS01. */
export function payrollDb(overrides: Partial<RecordResponse> = {}): RecordResponse {
  return record({
    id: PAYROLL_DB_ID,
    kind: 'component',
    systemId: SQL_ID,
    systemName: 'SQLCLUS01',
    name: 'Payroll database',
    aliases: [],
    shortDescription: 'Pay runs for Harbor HR.',
    typeCode: 'Infrastructure',
    classCode: null,
    ownerName: null,
    ownerEmail: null,
    templateId: DATABASE_TEMPLATE,
    templateName: 'Database',
    layout: [
      section('database', 'Database', [
        field('databaseName', 'database', 'Database name', 'text', { pinned: true }),
        field('instance', 'database', 'Instance', 'text'),
        field('dataOwner', 'database', 'Data owner', 'contact', { pinned: true }),
      ]),
      section('restore', 'Restore procedure', [field('restoreProcedure', 'restore', 'Restore procedure', 'richText')]),
    ],
    values: {
      databaseName: 'HarborPayroll',
      instance: 'MSSQLSERVER',
      dataOwner: { id: 'o1', name: 'Priya Raman', role: 'Payroll lead', phone: 'x4471', isInternal: true },
      restoreProcedure: '<ol><li>Tell Payroll.</li><li>Restore.</li></ol>',
    },
    pinnedFields: ['databaseName', 'dataOwner'],
    ...overrides,
  });
}

/** The Payroll database's links: Harbor HR and its Payroll export feed depend on it. */
export const PAYROLL_DB_LINKS: RecordLink[] = [
  link({ id: 'd1', recordId: PAYROLL_DB_ID, direction: 'incoming', otherRecordId: HARBOR_ID, otherRecordName: 'Harbor HR', otherRecordClassCode: 'A', label: 'Required by', note: 'Pay runs live here.' }),
  link({ id: 'd2', recordId: PAYROLL_DB_ID, direction: 'incoming', otherRecordId: FEED_ID, otherRecordName: 'Payroll export feed', otherRecordKind: 'component', otherRecordSystemId: HARBOR_ID, otherRecordSystemName: 'Harbor HR', otherRecordClassCode: 'A', otherRecordTemplateId: 't-interface', label: 'Required by' }),
];

/** The API's default upload limits (Storage options). */
export const UPLOAD_LIMITS = {
  maxBytes: 25 * 1024 * 1024,
  maxSizeText: '25 MB',
  extensions: ['png', 'jpg', 'jpeg', 'gif', 'webp', 'pdf', 'docx', 'xlsx', 'pptx', 'txt', 'csv', 'vsdx', 'zip'],
};

/** Whether the fake lookups report a failed read, and what "Try again" on the page calls (tests reset both). */
export const lookupsFailed = signal(false);
export const reloadLookups = vi.fn();

/** The upload limits, as if `GET attachments/limits` had answered. */
export const FIXED_UPLOAD_LIMITS = { provide: UploadLimitsService, useValue: { value: () => UPLOAD_LIMITS, ensure: () => undefined } };

/** What the record page needs in a test: HTTP to answer, the two routes, a fixed today and fixed lookups and templates. */
export const recordPageProviders = [
  provideHttpClient(),
  provideHttpClientTesting(),
  provideFieldTypes(),
  provideRouter(
    [
      { path: 'systems/:id', component: RecordPage, data: { kind: 'system' } },
      { path: 'systems/:id/history', component: RecordPage, data: { kind: 'system', view: 'history' } },
      { path: 'components/:id', component: RecordPage, data: { kind: 'component' } },
    ],
    withComponentInputBinding(),
  ),
  { provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') },
  {
    provide: LookupsService,
    useValue: {
      label: (_category: string, code: string) => code,
      find: (category: string, code: string) => (category === 'SystemClass' && code === 'A' ? { code: 'A', reviewCycleDays: 90 } : undefined),
      values: () => [],
      failed: () => lookupsFailed(),
      reload: reloadLookups,
    },
  },
  { provide: TemplatesService, useValue: { find: (id: string) => ({ 't-interface': { name: 'Interface', description: 'A feed or file transfer between two systems.' } })[id] } },
  { provide: RecordNames, useValue: { find: vi.fn() } },
  { provide: OrganizationService, useValue: { name: () => 'Riverton County IT' } },
  FIXED_UPLOAD_LIMITS,
];
