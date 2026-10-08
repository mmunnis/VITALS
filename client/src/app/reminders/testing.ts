import type { RecordReminders, Reminder, ReminderDelivery, ReminderEvent, ReminderLogEntry, ReminderLogItem, ReminderRun, ReminderSettings } from '../api/types';

/** Harbor HR's reminders as the 5 samples show them, on Saturday, October 3, 2026. */
export const TODAY = '2026-10-03';
export const NOW = new Date('2026-10-03T14:30:00Z');
export const HARBOR = 'b1000000-0000-7000-8000-000000000001';
export const TLS_REMINDER = 'c1000000-0000-7000-8000-000000000001';
export const SECRET_REMINDER = 'c1000000-0000-7000-8000-000000000002';
export const CERT_ITEM = 'd1000000-0000-7000-8000-000000000001';

export function delivered(email: string, overrides: Partial<ReminderDelivery> = {}): ReminderDelivery {
  return { email, name: null, state: 'delivered', attempts: 1, lastTriedAt: null, deliveredAt: null, problem: null, ...overrides };
}

export function sent(at: string, window: number | null, deliveries: ReminderDelivery[], ordinal = 1): ReminderEvent {
  return { at, kind: 'sent', window, ordinal, deliveries, by: null, note: null, quietUntil: null };
}

export function acknowledgedEvent(at: string, by: string, note: string, quietUntil: string | null, window: number | null = null): ReminderEvent {
  return { at, kind: 'acknowledged', window, ordinal: null, deliveries: [], by, note, quietUntil };
}

const FOUR = ['dana.whitfield@riverton.example', 'hris@riverton.example', 'priya.raman@riverton.example', 'marcus.lee@riverton.example'];

/** harbor.riverton.example (TLS): 12 days off, its 90- and 30-day reminders sent (Priya's 30-day one on the second try), the 7-day one next on Oct 8. */
export function harborTls(overrides: Partial<Reminder> = {}): Reminder {
  return {
    id: TLS_REMINDER,
    subject: 'expiry',
    fieldKey: 'certificates',
    itemId: CERT_ITEM,
    kind: 'certificate',
    name: 'harbor.riverton.example (TLS)',
    dueOn: '2026-10-15',
    days: 12,
    state: 'open',
    window: 30,
    next: { window: 7, on: '2026-10-08' },
    closed: null,
    events: [
      sent('2026-09-03T12:00:00Z', 90, FOUR.map((e) => delivered(e))),
      sent(
        '2026-09-15T12:00:00Z',
        30,
        FOUR.map((e) =>
          e.startsWith('priya')
            ? delivered(e, { attempts: 2, deliveredAt: '2026-09-16T12:00:00Z', problem: 'The relay refused priya.raman@riverton.example: 550 5.2.1 Mailbox unavailable' })
            : delivered(e),
        ),
      ),
    ],
    ...overrides,
  };
}

/** Northwind API client secret: renewed on Sep 22 (from Oct 31, 2026 to Feb 14, 2027), after Dana acknowledged it. */
export function renewedSecret(): Reminder {
  return {
    id: SECRET_REMINDER,
    subject: 'expiry',
    fieldKey: 'secrets',
    itemId: 'd1000000-0000-7000-8000-000000000002',
    kind: 'secret',
    name: 'Northwind API client secret',
    dueOn: '2026-10-31',
    days: 28,
    state: 'closed',
    window: 30,
    next: null,
    closed: { reason: 'renewed', at: '2026-09-22T20:48:00Z', by: 'Marcus Lee', changedTo: '2027-02-14' },
    events: [
      sent('2026-09-03T12:00:00Z', 90, FOUR.map((e) => delivered(e))),
      acknowledgedEvent('2026-09-10T16:05:00Z', 'Dana Whitfield', 'Asked Northwind for a new client secret, ticket NW-58812.', '2026-10-01', 90),
      { at: '2026-09-22T20:48:00Z', kind: 'closed', window: null, ordinal: null, deliveries: [], by: 'Marcus Lee', note: null, quietUntil: null },
    ],
  };
}

export function harborReminders(overrides: Partial<RecordReminders> = {}): RecordReminders {
  return {
    enabled: true,
    runAt: '07:00',
    timeZone: 'Central Standard Time',
    windows: [90, 30, 7],
    overdueRepeatDays: 7,
    today: TODAY,
    recipients: [
      { name: 'Dana Whitfield', email: 'dana.whitfield@riverton.example', role: 'owner' },
      { name: 'HRIS Team', email: 'hris@riverton.example', role: 'internal' },
      { name: 'Priya Raman', email: 'priya.raman@riverton.example', role: 'internal' },
      { name: 'Marcus Lee', email: 'marcus.lee@riverton.example', role: 'internal' },
    ],
    neverEmailed: [{ name: 'Northwind Support Desk', email: 'support@northwind.example', role: 'external' }],
    items: [harborTls(), renewedSecret()],
    components: [{ id: 'b1000000-0000-7000-8000-000000000002', name: 'Payroll export feed', open: 1 }],
    ...overrides,
  };
}

/** The Reminder settings as the sample's "On" state has them. */
export function reminderSettings(overrides: Partial<ReminderSettings> = {}): ReminderSettings {
  return {
    enabled: true,
    smtp: { host: 'smtp-relay.corp.riverton.example', port: 587, security: 'startTls', userName: 'svc-vitals-mail', passwordSet: true },
    senderName: 'VITALS',
    senderAddress: 'vitals@riverton.example',
    publicBaseUrl: 'https://vitals.riverton.example',
    runAt: '07:00',
    timeZone: 'Central Standard Time',
    windows: [90, 30, 7],
    overdueRepeatDays: 7,
    configured: [],
    configurationProblems: [],
    yourEmail: 'marcus.lee@riverton.example',
    status: {
      lastRun: { day: '2026-10-03', startedAt: '2026-10-03T12:00:00Z', finishedAt: '2026-10-03T12:00:04Z', server: 'vitals-app-02', state: 'finished', digests: 0, delivered: 0, failed: 1, retried: 1, problem: null },
      nextRunAt: '2026-10-04T12:00:00Z',
      waiting: 1,
      firstWaiting: 'fleet@riverton.example',
      firstWaitingAttempts: 2,
      digestsLast30Days: 38,
      peopleLast30Days: 11,
      acknowledgedLast30Days: 6,
    },
    version: 3,
    ...overrides,
  };
}

/** A reminder in a log line: Harbor HR’s Payroll export feed’s secret, in its 30-day window. */
export function logItem(overrides: Partial<ReminderLogItem> = {}): ReminderLogItem {
  return {
    reminderId: 'c1000000-0000-7000-8000-000000000002',
    recordId: 'e1000000-0000-7000-8000-000000000001',
    recordKind: 'component',
    recordName: 'Payroll export feed',
    systemId: 'b1000000-0000-7000-8000-000000000001',
    systemName: 'Harbor HR',
    subject: 'expiry',
    kind: 'secret',
    name: 'svc_harbor_sftp',
    dueOn: '2026-11-02',
    window: 30,
    ordinal: 1,
    ...overrides,
  };
}

/** A digest to one address, delivered at the 07:00 run on Oct 3. */
export function digestEntry(email: string, overrides: Partial<ReminderLogEntry> = {}): ReminderLogEntry {
  return {
    at: '2026-10-03T12:00:02Z',
    kind: 'digest',
    items: [logItem()],
    email,
    name: null,
    deliveryState: 'delivered',
    attempts: 1,
    problem: null,
    willRetry: false,
    by: null,
    note: null,
    quietUntil: null,
    reason: null,
    changedTo: null,
    ...overrides,
  };
}

/** The Oct 3 run on vitals-app-02. */
export function run(overrides: Partial<ReminderRun> = {}): ReminderRun {
  return { day: '2026-10-03', startedAt: '2026-10-03T12:00:00Z', finishedAt: '2026-10-03T12:00:04Z', server: 'vitals-app-02', state: 'finished', digests: 3, delivered: 2, failed: 1, retried: 0, problem: null, ...overrides };
}
