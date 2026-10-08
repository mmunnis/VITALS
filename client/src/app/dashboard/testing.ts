import type { DashboardExpiringItem, DashboardIncompleteItem, DashboardRecentItem, DashboardRecordSummary, DashboardResponse, DashboardReviewItem } from '../api/types';

/** The dashboard as the sample shows it on Saturday, October 3, 2026: the sample data's systems, and some of the brief's. */
export const TODAY = '2026-10-03';
export const NOW = new Date('2026-10-03T14:30:00Z');

export const HARBOR = 'b1000000-0000-7000-8000-000000000001';
export const FEED = 'b1000000-0000-7000-8000-000000000002';
export const PERMIT = 'b1000000-0000-7000-8000-000000000003';
export const KEYSTONE = 'b1000000-0000-7000-8000-000000000004';
export const CONSOLE = 'b1000000-0000-7000-8000-000000000005';
export const ERP = 'b1000000-0000-7000-8000-000000000006';

export function system(id: string, name: string, classCode: string | null = 'A'): DashboardRecordSummary {
  return { id, kind: 'system', name, systemId: id, systemName: name, classCode };
}

export function component(id: string, name: string, of: DashboardRecordSummary): DashboardRecordSummary {
  return { id, kind: 'component', name, systemId: of.id, systemName: of.name, classCode: of.classCode };
}

export const harbor = system(HARBOR, 'Harbor HR');
export const feed = component(FEED, 'Payroll export feed', harbor);
export const permit = system(PERMIT, 'Permit Portal');
export const keystone = system(KEYSTONE, 'Keystone Access');
export const managementConsole = component(CONSOLE, 'Management console', keystone);
export const erp = system(ERP, 'Riverton ERP', 'C');

export function expiring(item: Partial<DashboardExpiringItem> & Pick<DashboardExpiringItem, 'record' | 'name' | 'daysLeft'>): DashboardExpiringItem {
  const date = new Date(Date.UTC(2026, 9, 3 + item.daysLeft)).toISOString().slice(0, 10);
  const severity = item.daysLeft <= 7 ? 'critical' : item.daysLeft <= 30 ? 'warning' : 'upcoming';
  return { fieldKey: 'certificates', itemId: null, kind: 'certificate', expiresOn: date, severity, owner: null, contact: null, reminder: null, ...item };
}

export function reviewItem(item: Partial<DashboardReviewItem> & Pick<DashboardReviewItem, 'record' | 'ageDays' | 'cycleDays'>): DashboardReviewItem {
  const from = new Date(Date.UTC(2026, 9, 3 - item.ageDays)).toISOString().slice(0, 10);
  const due = new Date(Date.UTC(2026, 9, 3 - item.ageDays + item.cycleDays)).toISOString().slice(0, 10);
  const overdue = item.ageDays > item.cycleDays;
  return {
    owner: null,
    lastReviewedAt: `${from}T15:00:00Z`,
    countedFrom: from,
    nextReviewDue: due,
    overdueDays: overdue ? item.ageDays - item.cycleDays : null,
    dueInDays: overdue ? null : item.cycleDays - item.ageDays,
    reminder: null,
    ...item,
  };
}

export const expiringItems: DashboardExpiringItem[] = [
  expiring({ record: managementConsole, kind: 'certificate', name: 'keystone-mgmt.corp.riverton.example', daysLeft: 6, owner: 'Ana Okafor' }),
  expiring({ record: harbor, name: 'harbor.riverton.example (TLS)', itemId: 'd1000000-0000-7000-8000-000000000001', daysLeft: 12, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
  expiring({ record: feed, kind: 'secret', fieldKey: 'secrets', name: 'svc_harbor_sftp', daysLeft: 28, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
];

export const reviewItems: DashboardReviewItem[] = [
  reviewItem({ record: permit, ageDays: 212, cycleDays: 90, owner: 'Jordan Castillo' }),
  reviewItem({ record: erp, ageDays: 262, cycleDays: 365, lastReviewedAt: null }),
];

export const incompleteItems: DashboardIncompleteItem[] = [
  {
    record: erp,
    gaps: [
      { kind: 'required', fieldKey: 'supportContacts', label: 'Support contacts' },
      { kind: 'ownerEmail', fieldKey: null, label: null },
      { kind: 'knowledge', fieldKey: null, label: null },
    ],
  },
  { record: keystone, gaps: [{ kind: 'knowledge', fieldKey: null, label: null }] },
];

export const recentItems: DashboardRecentItem[] = [
  { record: harbor, at: '2026-09-30T15:00:00Z', change: 'Changed Certificates and secrets' },
  { record: feed, at: '2026-09-28T15:00:00Z', change: 'Changed Transfer settings' },
];

/** The dashboard as GET dashboard answers it, every panel on its first page of 5. */
export function dashboard(overrides: Partial<DashboardResponse> = {}): DashboardResponse {
  return {
    today: TODAY,
    mine: false,
    email: 'marcus.lee@riverton.example',
    systems: 7,
    expiring: { items: expiringItems, total: expiringItems.length, page: 1, pageSize: 5 },
    review: { items: reviewItems, total: reviewItems.length, page: 1, pageSize: 5 },
    incomplete: { items: incompleteItems, total: incompleteItems.length, page: 1, pageSize: 5 },
    recent: { items: recentItems, total: recentItems.length, page: 1, pageSize: 5 },
    ...overrides,
  };
}

/** A dashboard with nothing in any panel. */
export function emptyDashboard(overrides: Partial<DashboardResponse> = {}): DashboardResponse {
  const none = { items: [], total: 0, page: 1, pageSize: 5 };
  return dashboard({ expiring: none, review: none, incomplete: none, recent: none, ...overrides });
}
