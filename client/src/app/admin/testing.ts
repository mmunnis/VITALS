import type { AdminOverview, MeResponse, UserActivity, UserDetail, UserList, UserSummary } from '../api/types';

/** Saturday, October 3, 2026, at 14:32 where the tests run: the 6a samples' today. */
export const NOW = new Date(2026, 9, 3, 14, 32);

/** A moment on a day of the samples, in the reader's time zone. */
export function at(month: number, day: number, hour = 9, minute = 0, year = 2026): string {
  return new Date(year, month - 1, day, hour, minute).toISOString();
}

export const MARCUS: MeResponse = { id: 'u-marcus', userName: 'mlee', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example', roles: ['Reader', 'Editor', 'Administrator'] };
export const DANA: MeResponse = { id: 'u-dana', userName: 'dwhitfield', displayName: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', roles: ['Reader', 'Editor'] };
export const PRIYA: MeResponse = { id: 'u-priya', userName: 'praman', displayName: 'Priya Raman', email: 'priya.raman@riverton.example', roles: ['Reader'] };

/** The overview as the sample has it. */
export function overview(overrides: Partial<AdminOverview> = {}): AdminOverview {
  return {
    users: {
      accounts: 12,
      active: 11,
      administrators: [
        { id: 'u-marcus', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example' },
        { id: 'u-sam', displayName: 'Sam Whitaker', email: 'sam.whitaker@riverton.example' },
      ],
      withoutEmail: [{ id: 'u-rob', userName: 'rtanaka', displayName: 'Rob Tanaka' }],
      lastChange: { at: at(10, 1, 9, 3), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Grace Liu’s account was created' },
    },
    signIn: { mode: 'local', active: 11, linked: 0, lastMicrosoftSignIn: null, lastChange: null },
    lookups: { lists: 4, values: 14, notOffered: 1, lastChange: { at: at(9, 28, 10, 14), byId: 'u-sam', byName: 'Sam Whitaker', what: 'System classes' } },
    templates: { templates: 7, recordsOnOlderVersion: 2, lastChange: { at: at(6, 12), byId: 'u-sam', byName: 'Sam Whitaker', what: 'Vended System v3' } },
    settings: {
      organizationName: 'Riverton County IT',
      defaultReviewCycleDays: 365,
      publicAddress: 'https://vitals.riverton.example',
      lastChange: { at: at(10, 2), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Organization name' },
    },
    exportTheme: { accent: '#111B27', paper: 'letter', lastChange: { at: at(9, 21), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Accent colour' } },
    reminders: {
      enabled: true,
      status: {
        lastRun: { day: '2026-10-03', startedAt: at(10, 3, 7, 0), finishedAt: at(10, 3, 7, 1), server: 'vitals-app-02', state: 'finished', digests: 9, delivered: 8, failed: 1, retried: 0, problem: null },
        nextRunAt: at(10, 4, 7, 0),
        waiting: 1,
        firstWaiting: 'apps@riverton.example',
        firstWaitingAttempts: 1,
        digestsLast30Days: 38,
        peopleLast30Days: 9,
        acknowledgedLast30Days: 4,
      },
      lastChange: { at: at(9, 3, 7, 55), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Reminders turned on' },
    },
    at: at(10, 3, 14, 32),
    ...overrides,
  };
}

/** An account as the register lists it (an Editor, active, created by Marcus Lee on Jan 14, 2025). */
export function account(overrides: Partial<UserSummary> = {}): UserSummary {
  return {
    id: 'u-dana',
    userName: 'dwhitfield',
    displayName: 'Dana Whitfield',
    email: 'dana.whitfield@riverton.example',
    roles: ['Reader', 'Editor'],
    isActive: true,
    lockedOutUntil: null,
    lastSignInAt: at(10, 2, 9, 14),
    created: { at: at(1, 14, 9, 0, 2025), byId: 'u-marcus', byName: 'Marcus Lee' },
    deactivated: null,
    microsoft: null,
    lastSignInWith: 'password',
    unlinked: null,
    ...overrides,
  };
}

/** Some of the sample's accounts: Alan (deactivated), Dana, Grace (never signed in), Marcus (you), Rob (no email), Tomás (locked out). */
export const ACCOUNTS: UserSummary[] = [
  account({ id: 'u-alan', userName: 'apierce', displayName: 'Alan Pierce', email: 'alan.pierce@riverton.example', isActive: false, lastSignInAt: at(7, 31, 16, 20), deactivated: { at: at(8, 14), byId: 'u-marcus', byName: 'Marcus Lee' } }),
  account(),
  account({ id: 'u-grace', userName: 'gliu', displayName: 'Grace Liu', email: 'grace.liu@riverton.example', roles: ['Reader'], lastSignInAt: null, created: { at: at(10, 1, 9, 3), byId: 'u-marcus', byName: 'Marcus Lee' } }),
  account({ id: 'u-marcus', userName: 'mlee', displayName: 'Marcus Lee', email: 'marcus.lee@riverton.example', roles: ['Reader', 'Editor', 'Administrator'], lastSignInAt: at(10, 3, 8, 12), created: { at: at(1, 14, 9, 0, 2025), byId: null, byName: 'System' } }),
  account({ id: 'u-rob', userName: 'rtanaka', displayName: 'Rob Tanaka', email: null, lastSignInAt: at(9, 18, 10, 40) }),
  account({ id: 'u-tomas', userName: 'treyes', displayName: 'Tomás Reyes', email: 'tomas.reyes@riverton.example', roles: ['Reader'], lockedOutUntil: at(10, 3, 14, 47), lastSignInAt: at(9, 30, 11, 0) }),
];

/** A page of the register, with the sample's counts. */
export function userList(items: UserSummary[] = ACCOUNTS, overrides: Partial<UserList> = {}): UserList {
  return {
    items,
    total: items.length,
    page: 1,
    pageSize: 10,
    counts: { accounts: 12, active: 11, deactivated: 1, lockedOut: 1, withoutEmail: 1, readers: 4, editors: 6, administrators: 2, linked: 0 },
    signInMode: 'local',
    ...overrides,
  };
}

/** Dana's page: her account, a reset password, and the records with her email. */
export function danaDetail(overrides: Partial<UserDetail> = {}): UserDetail {
  return {
    user: account(),
    password: { event: 'reset', at: at(3, 9), byId: 'u-marcus', byName: 'Marcus Lee' },
    records: [
      { id: 'r-harbor', kind: 'system', name: 'Harbor HR', systemId: 'r-harbor', systemName: 'Harbor HR', roles: ['owner'] },
      { id: 'r-feed', kind: 'component', name: 'Payroll export feed', systemId: 'r-harbor', systemName: 'Harbor HR', roles: ['internal'] },
      { id: 'r-sso', kind: 'component', name: 'SAML sign-in connector', systemId: 'r-harbor', systemName: 'Harbor HR', roles: ['internal'] },
    ],
    microsoft: { mode: 'local', tenantName: null, lastSignInAt: null, history: [] },
    ...overrides,
  };
}

/** Some of Dana's changes, as the sample's Recent activity has them. */
export function danaActivity(): UserActivity[] {
  const harbor = { id: 'r-harbor', kind: 'system' as const, name: 'Harbor HR', systemId: 'r-harbor', systemName: 'Harbor HR', isArchived: false };
  const feed = { id: 'r-feed', kind: 'component' as const, name: 'Payroll export feed', systemId: 'r-harbor', systemName: 'Harbor HR', isArchived: false };
  return [
    { at: at(10, 2, 16, 5), action: 'update', entityType: 'System', record: harbor, subject: null, subjectKey: null, detail: 'Identity and Long description' },
    { at: at(10, 2, 15, 52), action: 'reveal', entityType: 'SecretValue', record: feed, subject: 'svc_harbor_sftp', subjectKey: null, detail: null },
    { at: at(10, 2, 11, 20), action: 'create', entityType: 'KnowledgeEntry', record: feed, subject: 'KB-0047 Payroll export rejected for a blank routing number', subjectKey: 'kb-47', detail: null },
    { at: at(10, 2, 9, 31), action: 'export', entityType: 'System', record: harbor, subject: null, subjectKey: null, detail: 'PDF' },
    { at: at(10, 1, 13, 57), action: 'create', entityType: 'Attachment', record: harbor, subject: 'harbor-sso-flow.png', subjectKey: null, detail: null },
    { at: at(9, 14, 9, 58), action: 'review', entityType: 'Review', record: feed, subject: null, subjectKey: null, detail: null },
  ];
}
