import type { TemplateRecord, TemplateRecords, TemplateRegister, TemplateRegisterItem } from '../../api/types';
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
