import type { AdminOverview, MeResponse } from '../api/types';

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
