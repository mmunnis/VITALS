import type { AdminOverview, MeResponse, SignInAccount, SignInSettings, UserActivity, UserDetail, UserList, UserSummary } from '../api/types';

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
    signIn: {
      mode: 'hybrid',
      active: 11,
      linked: 7,
      lastMicrosoftSignIn: { at: at(10, 3, 8, 12), userId: 'u-marcus', displayName: 'Marcus Lee' },
      lastChange: { at: at(9, 14, 9, 0), byId: 'u-marcus', byName: 'Marcus Lee', what: 'Sign-in mode set to Hybrid' },
    },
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
    audit: {
      changesLast7Days: 146,
      signInsToday: 9,
      failedLast7Days: 4,
      lockoutsLast7Days: 1,
      keptDays: 365,
      newest: {
        at: at(10, 3, 14, 26),
        userId: 'u-sam',
        userName: 'Sam Whitaker',
        events: [
          { id: 'e1', entityType: 'User', entityId: 'u-grace', recordId: null, action: 'update', area: 'users', what: 'Grace Liu', changes: {}, fields: [], template: null, kind: null },
          { id: 'e2', entityType: 'UserRole', entityId: 'u-grace/r-editor', recordId: null, action: 'create', area: 'users', what: 'Grace Liu', changes: { role: { new: 'Editor' } }, fields: [], template: null, kind: null },
        ],
      },
      records: [],
      accounts: [
        { id: 'u-sam', displayName: 'Sam Whitaker', userName: 'swhitaker', email: 'sam.whitaker@riverton.example', role: 'Administrator', isActive: true },
        { id: 'u-grace', displayName: 'Grace Liu', userName: 'gliu', email: 'grace.liu@riverton.example', role: 'Editor', isActive: true },
      ],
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
    lastSignInWith: null,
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

/** The active accounts of the SSO samples: 7 of 11 linked to Microsoft, Rob Tanaka with no email. */
export const SIGN_IN_ACCOUNTS: SignInAccount[] = (
  [
    ['u-ana', 'aokafor', 'Ana Okafor', 'Editor', true],
    ['u-dana', 'dwhitfield', 'Dana Whitfield', 'Editor', true],
    ['u-grace', 'gliu', 'Grace Liu', 'Reader', false],
    ['u-jordan', 'jcastillo', 'Jordan Castillo', 'Reader', false],
    ['u-lena', 'lbrooks', 'Lena Brooks', 'Editor', true],
    ['u-marcus', 'mlee', 'Marcus Lee', 'Administrator', true],
    ['u-nadia', 'nkerr', 'Nadia Kerr', 'Editor', true],
    ['u-priya', 'praman', 'Priya Raman', 'Reader', true],
    ['u-rob', 'rtanaka', 'Rob Tanaka', 'Editor', false],
    ['u-sam', 'swhitaker', 'Sam Whitaker', 'Administrator', true],
    ['u-tomas', 'treyes', 'Tomás Reyes', 'Reader', false],
  ] as const
).map(([id, userName, displayName, role, linked]) => ({ id, userName, displayName, role, linked, hasEmail: id !== 'u-rob' }));

/** The Sign-in page as the SSO sample has it: Hybrid, Riverton County's tenant and app, a secret, two groups. */
export function signInSettings(overrides: Partial<SignInSettings> = {}): SignInSettings {
  return {
    mode: 'hybrid',
    tenantId: '4d1c7a2e-9b3f-4e8a-a6d2-71f0c5b38e94',
    tenantName: 'Riverton County',
    clientId: '5b7e2c91-0d4a-4f6b-8e13-c2a9f7d6041b',
    clientSecret: { set: true, changedAt: at(9, 30, 10, 0), changedById: 'u-marcus', changedByName: 'Marcus Lee' },
    allowedGroups: [
      { id: '3f2a9c1e-7b44-4d0e-9a51-8c6e2f17b3d0', name: 'IT staff (all)' },
      { id: 'e8b1d4a7-2c90-4f3e-b6a8-15d73e9c0f42', name: 'IT contractors' },
    ],
    redirectUri: 'https://vitals.riverton.example/signin-oidc',
    authority: 'login.microsoftonline.com',
    microsoftReady: true,
    configured: [],
    configurationProblems: [],
    version: 4,
    status: {
      accounts: SIGN_IN_ACCOUNTS,
      lastMicrosoftSignIn: { at: at(10, 3, 8, 12), userId: 'u-marcus', displayName: 'Marcus Lee' },
      refusedLast7Days: 2,
      refusals: [
        { reason: 'noAccount', count: 1 },
        { reason: 'notInGroup', count: 1 },
      ],
      lastPasswordSignIn: null,
    },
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
