import type { AuditAccountRef, AuditField, AuditRecordRef, AuditSave, AuditSaveEvent, HistoryPerson, RecordHistory } from '../api/types';
import { type SaveContext, contextOf } from './save-view';

/**
 * Audit history test data, as the samples tell it: Harbor HR and its components at Riverton County IT, on Saturday,
 * October 10, 2026, at 14:32 in the reader's time zone.
 */

export const NOW = new Date(2026, 9, 10, 14, 32);
export const HARBOR = '0192f3a8-5c1e-7b2d-9e44-6a1f0c8d2b13';
export const FEED = '0192f3b1-77d0-7c4e-a1b9-3e5d20f8c6a7';
export const KIOSK = '0192f3c2-0000-7000-8000-00000000000c';
export const ERP = '0192f3c3-0000-7000-8000-00000000000d';
export const MARCUS = '0192e1d4-0000-7000-8000-0000000000a1';
export const DANA = '0192e1d4-0000-7000-8000-0000000000a2';
export const GRACE = '0192e1d4-0000-7000-8000-0000000000a3';
export const ROB = '0192e1d4-0000-7000-8000-0000000000a4';
export const SAM = '0192e1d4-0000-7000-8000-0000000000a5';

/** A moment on a day of the samples, in the reader's time zone. */
export function at(month: number, day: number, hour: number, minute: number, second = 0): string {
  return new Date(2026, month - 1, day, hour, minute, second).toISOString();
}

export const RECORDS: AuditRecordRef[] = [
  { id: HARBOR, kind: 'system', name: 'Harbor HR', systemId: null, systemName: null, isArchived: false },
  { id: FEED, kind: 'component', name: 'Payroll export feed', systemId: HARBOR, systemName: 'Harbor HR', isArchived: false },
  { id: KIOSK, kind: 'system', name: 'Timekeeping Kiosk', systemId: null, systemName: null, isArchived: false },
  { id: ERP, kind: 'system', name: 'Riverton ERP', systemId: null, systemName: null, isArchived: false },
];

export const ACCOUNTS: AuditAccountRef[] = [
  { id: MARCUS, displayName: 'Marcus Lee', userName: 'mlee', email: 'marcus.lee@riverton.example', role: 'Administrator', isActive: true },
  { id: DANA, displayName: 'Dana Whitfield', userName: 'dwhitfield', email: 'dana.whitfield@riverton.example', role: 'Editor', isActive: true },
  { id: GRACE, displayName: 'Grace Liu', userName: 'gliu', email: 'grace.liu@riverton.example', role: 'Editor', isActive: true },
  { id: ROB, displayName: 'Rob Tanaka', userName: 'rtanaka', email: null, role: 'Editor', isActive: true },
  { id: SAM, displayName: 'Sam Whitaker', userName: 'swhitaker', email: 'sam.whitaker@riverton.example', role: 'Administrator', isActive: true },
];

let next = 0;

/** An event, with what it was about by name. */
export function event(overrides: Partial<AuditSaveEvent> & Pick<AuditSaveEvent, 'entityType' | 'action'>): AuditSaveEvent {
  next++;
  return {
    id: `0192ffff-0000-7000-8000-${String(next).padStart(12, '0')}`,
    entityId: HARBOR,
    recordId: HARBOR,
    area: 'records',
    what: 'Harbor HR',
    changes: {},
    fields: [],
    template: null,
    kind: null,
    ...overrides,
  };
}

/** A save by someone (Marcus Lee unless said) at a moment, of some events. */
export function save(when: string, events: AuditSaveEvent[], userId: string | null = MARCUS): AuditSave {
  const account = ACCOUNTS.find((a) => a.id === userId);
  return { at: when, userId, userName: account?.displayName ?? (userId ? 'Someone' : 'System'), events };
}

export function auditField(key: string, label: string, type: string, section: string | null, extra: Partial<AuditField> = {}): AuditField {
  return { key, label, type, section, settings: null, inBefore: false, inAfter: false, ...extra };
}

/** A history page's context (Harbor HR's) or the Audit log's. */
export function ctx(recordId: string | null = HARBOR): SaveContext {
  return contextOf({ records: RECORDS, accounts: ACCOUNTS }, recordId);
}

/** Looks up a lookup's label: environments by name, link types by words. */
export function label(category: string, code: string): string {
  const labels: Record<string, string> = { PRD: 'Production', DEV: 'Development', 'depends-on': 'Depends on', 'integrates-with': 'Integrates with', Vended: 'Vended', A: 'A' };
  return category && labels[code] ? labels[code]! : code;
}

/** The six-field save of the sample: the description, the servers, the contract, the licences and a secret's expiry. */
export function harborChange(): AuditSave {
  return save(at(10, 10, 14, 5, 12), [
    event({
      entityType: 'System',
      action: 'update',
      changes: {
        document: {
          values: {
            longDescription: { old: '<p>Northwind hosts the application.</p>', new: '<p>Northwind hosts the application in its Central US region.</p>' },
            environments: {
              old: [
                { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App / SAML', environment: 'PRD' },
                { id: 's2', host: 'hrapp-p02.corp.riverton.example', ips: ['10.20.4.12'], role: 'App / roster sync', environment: 'PRD' },
                { id: 's3', host: 'hrapp-d01.corp.riverton.example', ips: ['10.40.4.11'], role: 'All roles', environment: 'DEV' },
              ],
              new: [
                { id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: ['10.20.4.11'], role: 'App / SAML', environment: 'PRD' },
                { id: 's2', host: 'hrapp-p02.corp.riverton.example', ips: ['10.20.4.22'], role: 'App / roster sync', environment: 'PRD' },
                { id: 's4', host: 'hrapp-p03.corp.riverton.example', ips: ['10.20.4.13'], role: 'App / reporting', environment: 'PRD' },
              ],
            },
            contractNumber: { old: 'NW-22-0193', new: 'NW-26-0611' },
            licenseCount: { old: 2100, new: 2250 },
            licenseModel: { old: 'Named users, annual subscription', new: 'Named users, three-year subscription' },
            secrets: {
              old: [{ id: 'k1', name: 'svc_harbor_sftp', expiresOn: '2026-10-31' }],
              new: [{ id: 'k1', name: 'svc_harbor_sftp', expiresOn: '2027-10-31' }],
            },
          },
        },
      },
      fields: [
        auditField('longDescription', 'Long description', 'richText', 'Overview'),
        auditField('environments', 'Servers', 'list', 'Environments', { settings: { itemType: 'server' } }),
        auditField('contractNumber', 'Contract number', 'text', 'Vendor'),
        auditField('licenseCount', 'License count', 'number', 'License and contract'),
        auditField('licenseModel', 'License model', 'text', 'License and contract'),
        auditField('secrets', 'Secrets', 'list', 'Certificates and secrets', { settings: { itemType: 'secret' } }),
      ],
      template: { id: 'tpl-vended', name: 'Vended System', version: 3, fromVersion: null },
    }),
  ]);
}

/** Harbor HR's history, as `GET records/{id}/history` answers it. */
export function history(overrides: Partial<RecordHistory> = {}): RecordHistory {
  const people: HistoryPerson[] = [
    { userId: DANA, name: 'Dana Whitfield', userName: 'dwhitfield' },
    { userId: MARCUS, name: 'Marcus Lee', userName: 'mlee' },
    { userId: null, name: 'VITALS', userName: null },
  ];
  return {
    recordId: HARBOR,
    kind: 'system',
    name: 'Harbor HR',
    total: 214,
    firstAt: new Date(2023, 2, 14, 9, 0).toISOString(),
    kinds: [
      { kind: 'record', saves: 96 },
      { kind: 'components', saves: 61 },
      { kind: 'knowledge', saves: 23 },
      { kind: 'attachments', saves: 9 },
      { kind: 'links', saves: 7 },
      { kind: 'reviews', saves: 11 },
      { kind: 'secrets', saves: 5 },
      { kind: 'exports', saves: 2 },
    ],
    components: 5,
    archivedComponents: 1,
    people,
    saves: [
      save(at(10, 10, 14, 7, 22), [event({ entityType: 'SecretValue', action: 'update', what: 'svc_harbor_sftp', changes: { fieldKey: { new: 'secrets' } }, fields: [auditField('secrets', 'Secrets', 'list', 'Certificates and secrets')], kind: 'secrets' })]),
      harborChange(),
      save(at(10, 9, 16, 20, 5), [event({ entityType: 'System', action: 'export', changes: { summary: 'on-call', format: 'pdf', fileName: 'harbor-hr-on-call-2026-10-09.pdf' }, kind: 'exports' })]),
    ],
    matching: 214,
    next: at(10, 9, 16, 20, 5),
    records: RECORDS,
    accounts: ACCOUNTS,
    ...overrides,
  };
}
