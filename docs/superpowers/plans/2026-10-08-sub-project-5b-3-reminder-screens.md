# VITALS sub-project 5b, plan 3: the reminders' screens. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ] `) syntax for tracking.

**Goal:** Sub-project 5b's screens (spec 5 section 3 "5b"; the approved samples `docs/design-samples/sub-project-5/acknowledge.html` and `reminders-admin.html`), on plan 2's API. **Acknowledge:** the dashboard's Expiring soon and Needs review rows gain Acknowledge for Editors, opening the Acknowledge dialog (what the reminder is about, its windows as a ladder, what acknowledging does, a required note), and an acknowledged row shows who, when and the note. **A record's reminders:** each system's and component's page has a Reminders section (who the emails go to and who never gets them; each reminder with its state, ladder and history; Acknowledge), the plate a reminder tag, and each certificate and secret a Reminders line; the email's Acknowledge link opens the record (after sign-in, as any link) with the dialog open. **Administrators:** the account menu gains Reminder settings (the relay, the sender, the public address, the run time, the windows, the overdue repeat, Send a test email, and how reminders stand) and the Reminders log (every digest, acknowledgement and closing, filtered and paged). All of it loads when first opened, so the initial bundle stays under its 550 kB budget. End-to-end tests set reminders up with a mail relay of the test's own, see the day's run send one digest a person, and acknowledge from the dashboard and from an email's link, with axe in light and dark.

**Architecture:**
- **Words (Task 10):** `reminders/reminders.service.ts`, `reminders/reminder-view.ts` (pure functions), `reminders/testing.ts`; the API's types named; five icons.
- **Acknowledge (Task 11):** `reminders/reminder-ladder.ts`, `acknowledge-dialog.ts`, `acknowledged-note.ts`; the expiring and review panels' last column.
- **A record (Task 12):** `reminders/record-reminders.ts`, `reminder-thread.ts`; the record page, its plate, the certificate and secret displays; the `?acknowledge=` link.
- **Administrators (Tasks 13 and 14):** `settings/reminder-settings-page.ts` with `reminder-windows.ts` and `reminder-status.ts`; `settings/reminders-log-page.ts` with `reminder-log-view.ts`; the routes; the account menu.
- **End to end (Task 15):** `e2e/smtp-sink.ts` and `e2e/reminders.spec.ts`; the accessibility and screenshot tests gain the two pages.
- **Docs (Task 16):** the README's "Reminders", its configuration and servers notes, and the design log's 5b section, for the three plans.

**Tech Stack:** Angular 22 (signals, `httpResource`, `linkedSignal`), Vitest, Playwright with axe, as before. No new package.

**Spec:** spec 5 (`docs/superpowers/specs/2026-10-08-vitals-dashboard-reminders-design.md`) section 3 "5b" and section 6 ("Playwright"). **Samples (approved by Michael on 2026-10-08):** `acknowledge.html` (the dialog, a record's reminders, the email's link, a Reader), `reminders-admin.html` (the settings: on, off, test sent, can't reach the relay, sign-in refused, set by configuration, the account menu; the log: last 7 days, not delivered, relay down, filtered to nothing), `reminder-email.html`. **Plans 1 and 2:** `2026-10-08-sub-project-5b-1-email-and-data.md` and `2026-10-08-sub-project-5b-2-reminder-run.md` (Decisions 96 to 104).

---

## Binding notes handled here

| Requirement or note (source) | Where |
|---|---|
| Expiring and overdue rows gain Acknowledge; an acknowledged row shows who, when and the note (spec 5 section 3) | Task 11, Decision 106 |
| The Acknowledge dialog on the dashboard and the record page, as the sample (the brief) | Tasks 11 and 12 |
| A record's reminders history and header tag, as the sample (spec 5 section 3; the brief) | Task 12, Decision 107 |
| Email links sign in normally, with no auth bypass (the brief) | Task 12: the link is an ordinary address; signed out, the app's guard sends the person to sign in and back (Decision 107) |
| The Reminders settings page from the account menu, as the sample: the relay, sender, schedule, windows, overdue repeat, on/off, Send a test email; configuration shown read-only (spec 5 section 3; the brief) | Task 13, Decision 108 |
| The Reminders log page from the account menu, as the sample (the brief) | Task 14, Decision 109 |
| Lazy-loaded, mindful of the initial bundle (about 547 of 550 kB) (the brief) | Tasks 13 and 14: each page is a chunk of its own; the initial bundle ends at 548.92 kB, no budget warning |
| Playwright: Acknowledge, the history, the settings page with a fake SMTP server capturing a test email; axe in light and dark (spec 5 section 6; the brief) | Task 15, Decision 110 |
| Never send real email: a local SMTP sink on a free port, stopped by the test (the brief) | Task 15 (`smtp-sink.ts`: 127.0.0.1, a port the system picks, closed in `finally`) |
| Compare the screens and the email with the samples (the brief) | Done while the plans were written (Decision 111 lists where they differ) |
| An independent review of the plans and code while they were written, with a security lens (the brief) | Decision 112 |
| Exit criteria are the plans' own checks: no review rounds, no screenshot sign-off (Michael, 2026-10-05) | "Sub-project 5b exit criteria" below |

## Decisions this plan makes (not settled by the spec or the design log)

Continuing plan 2's (101 to 104). Task 16 records 96 to 112 in `docs/design-log.md`.

105. **The words** (Task 10). The screens say what the API gives the way the samples do, from pure functions in `reminder-view.ts`, tested on the samples' own reminders (`reminders/testing.ts`: Harbor HR on Saturday, October 3, 2026). Times are the reader's own (the run time on the settings page says the server's zone). A window is "30 days", "on the day" or "expired"; a reminder's history lists each digest (to whom; an address that didn't get it in red, with why; "on the 2nd try"), each acknowledgement with its note and quiet day, and the next reminder (or "Reminders are off"). *Why:* the approved samples; one place for the words, tested once.
106. **Acknowledge** (Task 11). Expiring soon and Needs review get a last column (`col-act`) with Acknowledge for Editors and Administrators on rows not acknowledged; an acknowledged row shows its note under it (`AcknowledgedNote`: who, when, until when). The dialog is one per page (`AcknowledgeDialog`, a modal `dialog`): the record and item, the ladder of windows with where the date stands, what acknowledging does ("Quiet until the 7-day reminder on Oct 8"), and "What was done" (required, up to 500 characters, counted); a conflict (acknowledged or closed meanwhile) is said in the dialog; after it, the dashboard asks again. *Why:* spec 5 section 3; the approved sample.
107. **A record's reminders and the email's link** (Task 12). The record page asks `GET records/{id}/reminders` beside the record and shows the Reminders section after the record's own sections (in the outline, numbered), its reminders still coming first; the plate's tag ("Reminder open, cert · 12 d", or acknowledged) links to it; a certificate's or secret's display says its reminder's state and "See its reminders". A link with `?acknowledge={id}` (the email's) opens the dialog for that reminder for an Editor with "Opened from a reminder email"; a Reader is told Editors acknowledge; a reminder acknowledged or closed meanwhile, or not on this record, says so; the parameter then leaves the address (`replaceUrl`). The link carries no token: signed out, the person signs in first and lands there, as with any link. *Why:* spec 5 section 3 ("opened by the email's link, after sign-in"); the brief (no bypass).
108. **The Reminder settings page** (Task 13). `/settings/reminders`, for Administrators (`adminGuard`), loaded when first opened, titled "Reminder settings", with the Export theme page's unsaved-changes protection. Sections 01 to 05 as the sample: Sending; Mail relay (the password is "Password set" with Change and Remove, or an empty field with `autocomplete="new-password"`; it is sent only when typed or removed); Sender and links; When (the run time with the server's zone, the windows as chips with Add and their ladder, the overdue repeat); Test (Send a test email to the Administrator's own address, with the relay's answer: sent, or the problem's title, advice and what the relay said). Beside them, how reminders stand (on or off, the last run, the next, digests waiting with a link to the log, the last 30 days). Settings the configuration sets are read-only, dashed, with their key and a notice. The API's reasons go to their fields; a conflict offers to load the saved settings. The account menu gains Reminder settings and Reminders log, marking the page it is on. *Why:* spec 5 section 3; the approved sample.
109. **The Reminders log page** (Task 14). `/settings/reminders/log`, for Administrators, loaded when first opened, a register as the Systems list is: Record and Recipient or person (asked once they settle), State and Date (7, 30, 90 days or a year; from the address too, `?state=notDelivered`), chips for the filters in use, how many entries, Show (10, 25, 50, 100; remembered as `pageSizes["reminders.log"]`). Entries by the reader's day, each day with what its run did ("Run at 07:00 on vitals-app-02 · 3 digests · 1 not delivered"); a digest's line: when, "Digest sent" or "Not delivered", the record and item (several: by their systems, with "2 items" to open), the address, and its state (Delivered; Will retry, with the next try and, for a refused address, which record's contacts to fix; Gave up; Withdrawn; Unconfirmed); an acknowledgement's: who, the note, quiet until when; a closing's: why. When the last run couldn't reach the relay, a notice says so first, with Test the relay. *Why:* the approved sample.
110. **End to end** (Task 15). A mail relay in the test's own process (`smtp-sink.ts`: plain SMTP on 127.0.0.1, a port the system picks, keeping every message, refusing chosen addresses, sending nothing anywhere), started and closed by the test. The test gives the development administrator Marcus Lee's address, sets the relay up on the settings page, sends a test email (the sink has it), turns reminders on with a run time of 00:00 and waits for the job's next look (up to a minute or two), then checks one digest a person among the sample data's owners and internal contacts, Dana Whitfield's subject, greeting and links, the log (the refused address will retry), acknowledging from the dashboard and from Ana Okafor's email link, and axe in light and dark on the settings page, the log, the dialog and the record's reminders. Whatever happens it turns reminders off, clears the address and puts the theme back (acknowledgements stay, as they would), and closes its relay. `start-vitals.mjs` leaves the developer's own `Reminders__*` settings out of the run: configuration wins over the page, so they could otherwise send the sample data's digests through a real relay. The users API helpers move to `support.ts`; the keyboard test expects the plate's reminder tag first. *Why:* spec 5 section 6; the brief.
111. **Where the screens differ from the samples.** No organization name in the pages' text (only the export theme holds it). The settings page has no "See what a reminder email looks like" link. A system's footnote lists every component with how many reminders each has open. Times are the reader's own. The log has one line per digest, with how many tries, rather than one per try. *Why:* what VITALS knows, said accurately.
112. **An independent review read the plans and code as they were written,** with a security lens, in three rounds (the server side twice, then the screens and docs). It found the password's encryption, its redaction in the audit log and the API, the lease, the record-before-send order and the email links sound, and that nothing renders a record's text as HTML. Found and fixed: a saved password would have gone to a changed relay (now only to the relay it was saved for, user name included), and a configured one to whatever relay the page named (now only with the whole relay configured); a sign-in over plain text was allowed (now STARTTLS or TLS); subjects carried whole record names (now cut at 60 characters); a run's day was the server's local day (now the UTC day of its scheduled time); a change to the windows didn't change the settings' version; overdue reviews whose date moved were closed and opened again (now moved); recipients were everyone but external contacts (now an allowlist of owners and internal contacts); the log's address filter had no index; a relay could be serialized with its password; a run longer than its lease could be taken over while still sending (now a heartbeat); digests held back by a relay problem would have gone beside the next day's (now merged into them); a retry sent items acknowledged meanwhile (now withdrawn); the digests count could drift on a take-over; moves were unconditional updates; the job's tests raced their background loops; the end-to-end run inherited the developer's own `Reminders__*` settings (now left out) and could leave its relay open; an email's link to an archived record told an Editor only Editors could acknowledge; two claims in the docs didn't match the code. Accepted (recorded in the design log): the log is filtered in memory over its period; an Administrator may send test emails to their own address as often as the rate limit allows; every server in one time zone; a server on an older version neither sends nor closes reminders until stopped; a record's history shows why a digest wasn't delivered in the relay's words to everyone who can read it; the dialog on a record's page names the person rather than "you". *Why:* the brief.

## Conventions for every task

- Continue on `feature/5b-reminders`, after plan 2's tasks. Once the exit criteria pass, fill in "Status at merge" below and commit it (`docs: 5b status at merge`); then the pull request.
- Run every command from the repository root, with .NET 10 and Node.js 24 on the `PATH`, after `npm ci` in `client/`. Commit trailers name the model that wrote the commit.
- The client's unit tests answer each request themselves (`HttpTestingController`).
- **Ports:** Playwright starts the API on `VITALS_E2E_API_PORT` and the dev server on `VITALS_E2E_WEB_PORT` (5180 and 4200 unless set); choose any free pair, and stop any `dotnet run` of your own on them. The test's mail relay takes a free port of its own.
- **Never real email:** the end-to-end test's relay is the test's own; nothing is sent anywhere else.
- **Counts at the start** (where plan 2 ended): Email 30, Search 112, Export 191, Core 578, Data 908, Api 907 tests; the client 763; Playwright 106.

## File map (created or changed in this plan)

```
client/src/app/api/types.ts, shared/icon.ts                              the reminders' types; five icons
client/src/app/reminders/ (new)                                          the service, the words, the ladder, the dialog, the note,
                                                                           a record's section and its threads, testing.ts
client/src/app/dashboard/expiring-panel.ts, review-panel.ts,
  dashboard-page.ts, dashboard-page.html                                 Acknowledge
client/src/app/records/record-page.ts, .html, record-plate.ts,
  fields/record-context.ts, fields/types/certificate.ts, secret.ts      a record's reminders; the email's link
client/src/app/settings/ (new files)                                     the settings page, its windows and status, the log page and its words
client/src/app/app.routes.ts, shell/shell.ts,
  preferences/preferences.service.ts, styles/tokens.css                  routes, the account menu, the log's page size, sizes
client/e2e/smtp-sink.ts, reminders.spec.ts (new), support.ts,
  dashboard.spec.ts, accessibility.spec.ts, screens.spec.ts
README.md, docs/design-log.md
client/src/**/*.spec.ts                                                  the tests of each task
```

---

### Task 10: Reminders' types, service and words

Decision 105. The API's reminder types get their names in `api/types.ts`; `RemindersService` calls the endpoints (`acknowledge` trims the note, `testEmail` sends no version). `reminders/reminder-view.ts` says what the API gives as the samples do, in pure functions: a reminder's kind and window, the ladder of windows with where the date stands, what acknowledging does ("Quiet until the 7-day reminder on Oct 8"), a reminder's history as rows (what went to whom, a refused address in red with why, acknowledgements with their notes, the next reminder), the record plate's tag ("cert · 12 d") and a field's reminders line. Times are the reader's own. `reminders/testing.ts` holds the samples' reminders. Five icons: `ack`, `bell`, `log`, `mail`, `send`.

**Files:**
- Create: `client/src/app/reminders/reminder-view.ts`, `client/src/app/reminders/reminders.service.ts`
- Modify: `client/src/app/api/types.ts`, `client/src/app/shared/icon.ts`
- Test: `client/src/app/reminders/reminder-view.spec.ts`, `client/src/app/reminders/reminders.service.spec.ts`, `client/src/app/reminders/testing.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/reminders/testing.ts`:

~~~~ts
import type { RecordReminders, Reminder, ReminderDelivery, ReminderEvent, ReminderSettings } from '../api/types';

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
~~~~

Create `client/src/app/reminders/reminder-view.spec.ts`:

~~~~ts
import {
  acknowledgeWords,
  addDays,
  historyOf,
  kindIcon,
  kindLabel,
  ladderOf,
  ordinal,
  plateTag,
  quietUntil,
  sentenceList,
  when,
  windowAfterAcknowledging,
} from './reminder-view';
import { TODAY, acknowledgedEvent, delivered, harborReminders, harborTls, renewedSecret, sent } from './testing';

const WINDOWS = [90, 30, 7];

describe('reminder words', () => {
  it('counts days, orders and lists as sentences do', () => {
    expect(addDays('2026-10-15', -7)).toBe('2026-10-08');
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02');
    expect([1, 2, 3, 4, 11, 12, 13, 21, 22, 101].map(ordinal)).toEqual(['1st', '2nd', '3rd', '4th', '11th', '12th', '13th', '21st', '22nd', '101st']);
    expect([[], ['Dana'], ['Dana', 'HRIS Team'], ['Dana', 'HRIS Team', 'Priya Raman', 'you']].map(sentenceList)).toEqual(['', 'Dana', 'Dana and HRIS Team', 'Dana, HRIS Team, Priya Raman and you']);
  });

  it('names what a reminder is about, with its icon', () => {
    expect([kindLabel(harborTls()), kindLabel(renewedSecret()), kindLabel({ subject: 'expiry', kind: 'date' }), kindLabel({ subject: 'review', kind: null })]).toEqual([
      'Certificate',
      'Secret',
      'Watched date',
      'Review overdue',
    ]);
    expect([kindIcon(harborTls()), kindIcon(renewedSecret()), kindIcon({ subject: 'expiry', kind: 'date' }), kindIcon({ subject: 'review', kind: null })]).toEqual(['cert', 'key', 'cal', 'clock']);
  });
});

describe('the window ladder', () => {
  it('lights the windows that went, marks the next and puts today inside its step', () => {
    const ladder = ladderOf(harborTls(), WINDOWS, TODAY);

    expect(ladder.stops).toEqual([
      { label: '90', days: true, state: 'sent', sub: 'Sent Sep 3' },
      { label: '30', days: true, state: 'sent', sub: 'Sent Sep 15' },
      { label: '7', days: true, state: 'next', sub: 'Next · Oct 8' },
      { label: 'Expires', days: false, state: 'end', sub: 'Oct 15' },
    ]);
    expect(ladder.needle).toEqual({ pos: (1 + 18 / 23) / 3, key: 'Today', value: '12 days', side: '' });
    expect(ladder.spoken).toBe('Reminder windows: 90 days, Sent Sep 3; 30 days, Sent Sep 15; 7 days, Next · Oct 8; Expires, Oct 15. Today, 12 days.');
  });

  it('shows a window that passed before the item had a reminder as not sent, and an acknowledged one in amber', () => {
    const skipped = harborTls({ events: [sent('2026-09-20T12:00:00Z', 30, [delivered('dana.whitfield@riverton.example')])] });
    const acknowledged = harborTls({ days: 6, dueOn: '2026-10-09', window: 7, next: { window: 0, on: '2026-10-09' }, events: [acknowledgedEvent('2026-10-02T21:40:00Z', 'Ana Okafor', 'New certificate requested.', '2026-10-09', 7)] });

    expect(ladderOf(skipped, WINDOWS, TODAY).stops[0]).toEqual({ label: '90', days: true, state: 'skip', sub: 'Not sent' });
    expect(ladderOf(acknowledged, WINDOWS, TODAY).stops.slice(2)).toEqual([
      { label: '7', days: true, state: 'ack', sub: 'Acknowledged Oct 2' },
      { label: 'Expires', days: false, state: 'end', sub: 'Oct 9' },
    ]);
  });

  it('says an expired date expired, and has no needle once closed', () => {
    const expired = harborTls({ days: -3, dueOn: '2026-09-30', window: 0, next: null, events: [sent('2026-09-30T12:00:00Z', 0, [])] });

    const ladder = ladderOf(expired, WINDOWS, TODAY);

    expect(ladder.stops.at(-1)).toEqual({ label: 'Expired', days: false, state: 'end sent', sub: 'Sent Sep 30' });
    expect(ladder.needle).toEqual({ pos: 1, key: 'Expired', value: '3 days ago', side: 'right' });
    expect(ladderOf(renewedSecret(), WINDOWS, TODAY).needle).toBeNull();
  });

  it('draws an overdue review as its due date, its first and latest reminders and the next', () => {
    const review = harborTls({
      subject: 'review',
      kind: null,
      fieldKey: null,
      itemId: null,
      name: 'Permit Portal',
      dueOn: '2026-06-03',
      days: 122,
      window: null,
      next: { window: null, on: '2026-10-08' },
      events: [sent('2026-09-03T12:00:00Z', null, [], 1), sent('2026-09-24T12:00:00Z', null, [], 4), sent('2026-10-01T12:00:00Z', null, [], 5)],
    });

    const ladder = ladderOf(review, WINDOWS, TODAY);

    expect(ladder.stops.map((s) => `${s.label} ${s.sub}`)).toEqual(['Due Jun 3', '1st Sent Sep 3', '5th Sent Oct 1', 'Next Oct 8']);
    expect(ladder.needle).toEqual({ pos: (2 + 2 / 7) / 3, key: 'Today', value: '122 days overdue', side: '' });
    expect(ladder.spoken.startsWith('Overdue review reminders: Due, Jun 3; 1st, Sent Sep 3')).toBe(true);
  });
});

describe('acknowledging', () => {
  it('says how long it quiets a date, what closes it and who gets its reminders', () => {
    const recipients = harborReminders().recipients;

    expect(windowAfterAcknowledging(harborTls(), WINDOWS)).toBe(7);
    expect(acknowledgeWords(harborTls(), WINDOWS, 7, TODAY, recipients, 'Marcus.Lee@riverton.example')).toEqual({
      lead: 'Acknowledging quiets this until the 7-day reminder on Oct 8.',
      more: 'Renewing it (changing its expiry date) closes it. Reminders for it go to Dana Whitfield, HRIS Team, Priya Raman and you.',
    });
    expect(acknowledgeWords(harborTls({ days: 6, dueOn: '2026-10-09', window: 7 }), WINDOWS, 7, TODAY, [], null).lead).toBe('Acknowledging quiets this until the day it expires, Oct 9.');
    expect(acknowledgeWords(harborTls({ days: -3, dueOn: '2026-09-30', window: 0 }), WINDOWS, 7, TODAY, [], null)).toEqual({
      lead: 'This was its last reminder.',
      more: 'Acknowledging records what was done; the item closes when its expiry date changes.',
    });
  });

  it('quiets an overdue review for a repeat, until it is reviewed', () => {
    const review = harborTls({ subject: 'review', kind: null, name: 'Permit Portal', dueOn: '2026-06-03', days: 122, window: null });

    expect(acknowledgeWords(review, WINDOWS, 7, TODAY, [], null)).toEqual({ lead: 'Acknowledging quiets this for 7 days, until Oct 10.', more: 'Marking Permit Portal as reviewed closes it.' });
  });

  it('says how long an acknowledgement keeps a reminder quiet', () => {
    const date = { subject: 'expiry' as const, dueOn: '2026-10-15' };

    expect(quietUntil({ quietUntil: '2026-10-08' }, date)).toBe('Quiet until the 7-day reminder on Oct 8');
    expect(quietUntil({ quietUntil: '2026-10-15' }, date)).toBe('Quiet until it expires on Oct 15');
    expect(quietUntil({ quietUntil: null }, date)).toBe('Quiet until its expiry date changes');
    expect(quietUntil({ quietUntil: '2026-10-10' }, { subject: 'review', dueOn: '2026-06-03' })).toBe('Quiet until Oct 10');
    expect(quietUntil({ quietUntil: null }, { subject: 'review', dueOn: '2026-06-03' })).toBe('Quiet until it is reviewed');
  });
});

describe('a reminder’s history', () => {
  it('lists what went to whom, a delivery that needed a second try, and when the next goes', () => {
    const rows = historyOf(harborTls(), harborReminders().recipients, '07:00');

    expect(rows.map((r) => [r.event, r.tone])).toEqual([
      ['Sent · 90 days', ''],
      ['Sent · 30 days', ''],
      ['Sent again', 'retry'],
      ['Next · 7 days', 'next'],
    ]);
    expect(rows[0].when).toBe(when('2026-09-03T12:00:00Z'));
    expect(rows[1].to.filter((c) => c.failed).map((c) => c.email)).toEqual(['priya.raman@riverton.example']);
    expect(rows[1].errors).toEqual(['Not delivered to priya.raman@riverton.example at first: The relay refused priya.raman@riverton.example: 550 5.2.1 Mailbox unavailable. Tried again at the next run.']);
    expect(rows[2].text).toBe('Delivered on the 2nd try.');
    expect(rows[3]).toEqual(expect.objectContaining({ when: 'Oct 8 · 07:00', text: 'Goes to the same 4 addresses, unless the certificate is renewed first.' }));
  });

  it('shows who acknowledged it with their note, and who closed it', () => {
    const rows = historyOf(renewedSecret(), [], '07:00');

    expect(rows.map((r) => r.event)).toEqual(['Sent · 90 days', 'Acknowledged', 'Closed']);
    expect([rows[1].who, rows[1].text, rows[1].note]).toEqual(['Dana Whitfield', ' · quiet until the 30-day reminder on Oct 1', 'Asked Northwind for a new client secret, ticket NW-58812.']);
    expect([rows[2].who, rows[2].text]).toEqual(['Marcus Lee', ' changed its expiry date from Oct 31 to Feb 14.']);
  });

  it('says why a delivery failed and whether it will be tried again', () => {
    const reminder = harborTls({
      events: [
        sent('2026-10-02T12:00:00Z', 30, [
          delivered('fleet@riverton.example', { state: 'failed', problem: 'The relay refused fleet@riverton.example: 550 5.1.1 No such mailbox' }),
          delivered('rob@riverton.example', { state: 'gaveUp', attempts: 3, problem: 'The relay refused rob@riverton.example: 550 5.1.1' }),
          delivered('ana@riverton.example', { state: 'unconfirmed' }),
        ]),
      ],
    });

    expect(historyOf(reminder, [], '07:00')[0].errors).toEqual([
      'Not delivered to fleet@riverton.example: The relay refused fleet@riverton.example: 550 5.1.1 No such mailbox. It will be tried again at the next run.',
      'Not delivered to rob@riverton.example: The relay refused rob@riverton.example: 550 5.1.1. Tried 3 times; it won’t be tried again.',
      'Not confirmed for ana@riverton.example: the server sending it stopped before the relay answered, so it may have arrived.',
    ]);
    expect(historyOf(reminder, [], '07:00').at(-1)!.text).toBe('Nobody gets it: the record has no owner email or internal support contact with an address.');
  });
});

describe('the record plate’s tag', () => {
  it('shows the soonest open reminder, or an acknowledged one when every open one is', () => {
    expect(plateTag(harborReminders().items)).toEqual({ acknowledged: false, text: 'cert · 12 d' });
    expect(plateTag([harborTls({ state: 'acknowledged' })])).toEqual({ acknowledged: true, text: 'cert · 12 d' });
    expect(plateTag([renewedSecret(), harborTls({ id: null })])).toBeNull();
  });
});
~~~~

Create `client/src/app/reminders/reminders.service.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import type { ReminderSettingsRequest } from '../api/types';
import { RemindersService } from './reminders.service';
import { HARBOR, harborReminders, harborTls, reminderSettings } from './testing';

describe('RemindersService', () => {
  let http: HttpTestingController;
  let service: RemindersService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(RemindersService);
  });

  afterEach(() => http.verify());

  it('reads a record’s reminders', async () => {
    const read = service.forRecord(HARBOR);
    http.expectOne({ method: 'GET', url: `/api/v1/records/${HARBOR}/reminders` }).flush(harborReminders());

    expect((await read).items).toHaveLength(2);
  });

  it('acknowledges with the note trimmed', async () => {
    const done = service.acknowledge({ recordId: HARBOR, subject: 'expiry', fieldKey: 'certificates', itemId: 'i-1', dueOn: '2026-10-15', note: '  Renewal requested.  ' });
    const request = http.expectOne({ method: 'POST', url: '/api/v1/reminders/acknowledge' });
    expect(request.request.body).toEqual({ recordId: HARBOR, subject: 'expiry', fieldKey: 'certificates', itemId: 'i-1', dueOn: '2026-10-15', note: 'Renewal requested.' });
    request.flush(harborTls({ state: 'acknowledged' }));

    expect((await done).state).toBe('acknowledged');
  });

  it('reads and saves the settings, and tests without the version', async () => {
    const settings: ReminderSettingsRequest = {
      enabled: true,
      smtp: { host: 'smtp-relay.corp.riverton.example', port: 587, security: 'startTls', userName: null, password: null },
      senderName: 'VITALS',
      senderAddress: 'vitals@riverton.example',
      publicBaseUrl: 'https://vitals.riverton.example',
      runAt: '07:00',
      windows: [90, 30, 7],
      overdueRepeatDays: 7,
      expectedVersion: 3,
    };

    const read = service.settings();
    http.expectOne({ method: 'GET', url: '/api/v1/settings/reminders' }).flush(reminderSettings());
    const saved = service.saveSettings(settings);
    const put = http.expectOne({ method: 'PUT', url: '/api/v1/settings/reminders' });
    expect(put.request.body).toEqual(settings);
    put.flush(reminderSettings({ version: 4 }));
    const tested = service.testEmail(settings);
    const test = http.expectOne({ method: 'POST', url: '/api/v1/settings/reminders/test' });
    expect(test.request.body).toEqual({ ...settings, expectedVersion: undefined });
    expect(JSON.stringify(test.request.body)).not.toContain('expectedVersion');
    test.flush({ delivered: true, to: 'marcus.lee@riverton.example', problem: null });

    expect((await read).version).toBe(3);
    expect((await saved).version).toBe(4);
    expect((await tested).delivered).toBe(true);
  });

  it('asks the log with the filters it has, trimmed', async () => {
    const page = service.log({ record: ' Harbor ', person: '', state: 'notDelivered', days: 30, page: 2, pageSize: 25 });
    const request = http.expectOne((r) => r.url === '/api/v1/reminders');
    expect(request.request.params.keys().sort()).toEqual(['days', 'page', 'pageSize', 'record', 'state']);
    expect(request.request.params.get('record')).toBe('Harbor');
    request.flush({ entries: [], total: 0, page: 2, pageSize: 25, runs: [] });

    expect((await page).page).toBe(2);
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./reminder-view"
✘ [ERROR] Could not resolve "./reminders.service"
✘ [ERROR] TS2305: Module '"../api/types"' has no exported member 'RecordReminders'. 
✘ [ERROR] TS2305: Module '"../api/types"' has no exported member 'Reminder'. 
~~~~

- [ ] **Step 3: The types, the icons, the service and the words**

In `client/src/app/api/types.ts`, replace:

~~~~ts
export type DashboardIncompleteItem = Schemas['DashboardIncompleteItem'];
export type DashboardGap = Schemas['DashboardGap'];
export type DashboardRecentItem = Schemas['DashboardRecentItem'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
~~~~

with:

~~~~ts
export type DashboardIncompleteItem = Schemas['DashboardIncompleteItem'];
export type DashboardGap = Schemas['DashboardGap'];
export type DashboardRecentItem = Schemas['DashboardRecentItem'];
export type DashboardReminder = Schemas['DashboardReminder'];

/** Reminders (sub-project 5b): a record's, acknowledging one, the settings and the test email, and the log. */
export type RecordReminders = Schemas['RecordRemindersResponse'];
export type Reminder = Schemas['ReminderResponse'];
export type ReminderEvent = Schemas['ReminderEventResponse'];
export type ReminderDelivery = Schemas['ReminderDeliveryResponse'];
export type ReminderPerson = Schemas['ReminderPersonResponse'];
export type ReminderAcknowledgement = Schemas['ReminderAcknowledgementResponse'];
export type AcknowledgeReminderRequest = Schemas['AcknowledgeReminderRequest'];
export type ReminderSettings = Schemas['ReminderSettingsResponse'];
export type ReminderSettingsRequest = Schemas['ReminderSettingsRequest'];
export type ReminderStatus = Schemas['ReminderStatusResponse'];
export type ReminderRun = Schemas['ReminderRunResponse'];
export type TestEmailResult = Schemas['TestEmailResponse'];
export type ReminderLog = Schemas['ReminderLogResponse'];
export type ReminderLogEntry = Schemas['ReminderLogEntryResponse'];
export type ReminderLogItem = Schemas['ReminderLogItemResponse'];
export type SmtpSecurity = Schemas['SmtpSecurity'];

/** The API's base path. Requests use it relatively, so the browser stays on one origin (and Angular adds the XSRF header). */
export const apiBase = '/api/v1';
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconName =
  | 'alert' | 'archive' | 'arrow' | 'bold' | 'book' | 'cal' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'logout' | 'monitor' | 'moon' | 'olist' | 'palette' | 'paper' | 'plus'
  | 'retry' | 'search' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';

/**
 * An icon from the Direction A samples' symbol set, drawn inline (no sprite file, nothing loaded from elsewhere). It is
~~~~

with:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconName =
  | 'ack' | 'alert' | 'archive' | 'arrow' | 'bell' | 'bold' | 'book' | 'cal' | 'cert' | 'check' | 'chev' | 'chevl' | 'clock' | 'code' | 'copy' | 'dash'
  | 'db' | 'dn' | 'down' | 'download' | 'edit' | 'export' | 'ext' | 'eye' | 'eyeoff' | 'file' | 'filter' | 'history' | 'image'
  | 'info' | 'italic' | 'key' | 'layers' | 'link' | 'list' | 'lock' | 'log' | 'logout' | 'mail' | 'monitor' | 'moon' | 'olist' | 'palette' | 'paper' | 'plus'
  | 'retry' | 'search' | 'send' | 'server' | 'sun' | 'systems' | 'template' | 'trash' | 'unlink' | 'up' | 'upload' | 'user' | 'x' | 'zip';

/**
 * An icon from the Direction A samples' symbol set, drawn inline (no sprite file, nothing loaded from elsewhere). It is
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
  template: `
    <svg [attr.class]="classes()" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (name()) {
        @case ('alert') { <svg:path d="M12 3.5L2.5 20h19z"/><svg:path d="M12 10v4.5M12 17.3v.2"/> }
        @case ('archive') { <svg:rect x="3" y="4" width="18" height="5" rx="1"/><svg:path d="M5 9v11h14V9M10 13h4"/> }
        @case ('arrow') { <svg:path d="M4 12h15M13 6l6 6-6 6"/> }
        @case ('bold') { <svg:path d="M7 4h6a4 4 0 0 1 0 8H7zM7 12h7a4 4 0 0 1 0 8H7z"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cal') { <svg:rect x="3.5" y="5" width="17" height="15" rx="1"/><svg:path d="M3.5 10h17M8 3v4M16 3v4"/> }
~~~~

with:

~~~~ts
  template: `
    <svg [attr.class]="classes()" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (name()) {
        @case ('ack') { <svg:path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z"/><svg:path d="M9.5 11.5l2 2 3.5-3.5"/> }
        @case ('alert') { <svg:path d="M12 3.5L2.5 20h19z"/><svg:path d="M12 10v4.5M12 17.3v.2"/> }
        @case ('archive') { <svg:rect x="3" y="4" width="18" height="5" rx="1"/><svg:path d="M5 9v11h14V9M10 13h4"/> }
        @case ('arrow') { <svg:path d="M4 12h15M13 6l6 6-6 6"/> }
        @case ('bell') { <svg:path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z"/><svg:path d="M10 20.5a2 2 0 0 0 4 0"/> }
        @case ('bold') { <svg:path d="M7 4h6a4 4 0 0 1 0 8H7zM7 12h7a4 4 0 0 1 0 8H7z"/> }
        @case ('book') { <svg:path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><svg:path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><svg:path d="M9 7h6"/> }
        @case ('cal') { <svg:rect x="3.5" y="5" width="17" height="15" rx="1"/><svg:path d="M3.5 10h17M8 3v4M16 3v4"/> }
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
        @case ('link') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/> }
        @case ('list') { <svg:path d="M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01"/> }
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('logout') { <svg:path d="M15 4h4v16h-4"/><svg:path d="M10 8l-4 4 4 4M6 12h11"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
~~~~

with:

~~~~ts
        @case ('link') { <svg:path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><svg:path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/> }
        @case ('list') { <svg:path d="M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01"/> }
        @case ('lock') { <svg:rect x="5" y="11" width="14" height="10" rx="1"/><svg:path d="M8 11V7a4 4 0 0 1 8 0v4"/> }
        @case ('log') { <svg:path d="M6 3h9l4 4v14H6z"/><svg:path d="M9 11h7M9 14.5h7M9 18h4"/> }
        @case ('logout') { <svg:path d="M15 4h4v16h-4"/><svg:path d="M10 8l-4 4 4 4M6 12h11"/> }
        @case ('mail') { <svg:rect x="3" y="5" width="18" height="14" rx="1"/><svg:path d="M3.5 6l8.5 7 8.5-7"/> }
        @case ('monitor') { <svg:rect x="3" y="4" width="18" height="12" rx="1"/><svg:path d="M8 20h8M12 16v4"/> }
        @case ('moon') { <svg:path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/> }
        @case ('olist') { <svg:path d="M10 6h10M10 12h10M10 18h10M4 4.5h1.5V9M4 14h2.5L4 18h2.5"/> }
~~~~

In `client/src/app/shared/icon.ts`, replace:

~~~~ts
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
        @case ('server') { <svg:rect x="4" y="4" width="16" height="6" rx="1"/><svg:rect x="4" y="14" width="16" height="6" rx="1"/><svg:path d="M8 7h.01M8 17h.01"/> }
        @case ('sun') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M12 2.5v2M12 19.5v2M4.6 4.6l1.4 1.4M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4L6 18M18 6l1.4-1.4"/> }
        @case ('systems') { <svg:rect x="3" y="4" width="18" height="7" rx="1"/><svg:rect x="3" y="13" width="18" height="7" rx="1"/><svg:path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/> }
~~~~

with:

~~~~ts
        @case ('plus') { <svg:path d="M12 5v14M5 12h14"/> }
        @case ('retry') { <svg:path d="M20 12a8 8 0 1 1-2.3-5.7"/><svg:path d="M20 4v5h-5"/> }
        @case ('search') { <svg:circle cx="11" cy="11" r="6.5"/><svg:path d="M20 20l-4.2-4.2"/> }
        @case ('send') { <svg:path d="M21 3L10 14"/><svg:path d="M21 3l-7 18-4-7-7-4z"/> }
        @case ('server') { <svg:rect x="4" y="4" width="16" height="6" rx="1"/><svg:rect x="4" y="14" width="16" height="6" rx="1"/><svg:path d="M8 7h.01M8 17h.01"/> }
        @case ('sun') { <svg:circle cx="12" cy="12" r="4"/><svg:path d="M12 2.5v2M12 19.5v2M4.6 4.6l1.4 1.4M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4L6 18M18 6l1.4-1.4"/> }
        @case ('systems') { <svg:rect x="3" y="4" width="18" height="7" rx="1"/><svg:rect x="3" y="13" width="18" height="7" rx="1"/><svg:path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/> }
~~~~

Create `client/src/app/reminders/reminders.service.ts`:

~~~~ts
import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  type AcknowledgeReminderRequest,
  type RecordReminders,
  type Reminder,
  type ReminderLog,
  type ReminderSettings,
  type ReminderSettingsRequest,
  type TestEmailResult,
  apiBase,
} from '../api/types';

/** The longest note an acknowledgement takes. */
export const MAX_ACK_NOTE = 500;

/** The log's filters, as the Reminders log page sends them. */
export interface ReminderLogQuery {
  readonly record?: string;
  readonly person?: string;
  readonly state?: 'delivered' | 'notDelivered' | 'acknowledged' | 'closed' | null;
  readonly days?: number;
  readonly page?: number;
  readonly pageSize?: number;
}

/**
 * Reminders (sub-project 5 spec 3 "5b"): a record's (`GET records/{id}/reminders`), acknowledging one
 * (`POST reminders/acknowledge`), and for Administrators the settings (`GET` and `PUT settings/reminders`), the test
 * email (`POST settings/reminders/test`) and the log (`GET reminders`).
 */
@Injectable({ providedIn: 'root' })
export class RemindersService {
  private readonly http = inject(HttpClient);

  forRecord(recordId: string): Promise<RecordReminders> {
    return firstValueFrom(this.http.get<RecordReminders>(`${apiBase}/records/${encodeURIComponent(recordId)}/reminders`));
  }

  /** Acknowledges a reminder with a note, trimmed: the reminder as it stands after. */
  acknowledge(request: AcknowledgeReminderRequest): Promise<Reminder> {
    return firstValueFrom(this.http.post<Reminder>(`${apiBase}/reminders/acknowledge`, { ...request, note: request.note?.trim() ?? '' }));
  }

  settings(): Promise<ReminderSettings> {
    return firstValueFrom(this.http.get<ReminderSettings>(`${apiBase}/settings/reminders`));
  }

  saveSettings(request: ReminderSettingsRequest): Promise<ReminderSettings> {
    return firstValueFrom(this.http.put<ReminderSettings>(`${apiBase}/settings/reminders`, request));
  }

  /** Sends a test email through the relay on the page, saved or not. */
  testEmail(request: ReminderSettingsRequest): Promise<TestEmailResult> {
    return firstValueFrom(this.http.post<TestEmailResult>(`${apiBase}/settings/reminders/test`, { ...request, expectedVersion: undefined }));
  }

  log(query: ReminderLogQuery): Promise<ReminderLog> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value).trim());
      }
    }

    return firstValueFrom(this.http.get<ReminderLog>(`${apiBase}/reminders`, { params }));
  }
}
~~~~

Create `client/src/app/reminders/reminder-view.ts`:

~~~~ts
import type { Reminder, ReminderAcknowledgement, ReminderDelivery, ReminderEvent, ReminderPerson } from '../api/types';
import { daysBetween, formatShortDay } from '../shared/dates';
import type { IconName } from '../shared/icon';

/** A calendar day moved by some days ("2026-10-15", -7 → "2026-10-08"). */
export function addDays(day: string, days: number): string {
  const [y, m, d] = day.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10);
}

const dayFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/** When something happened, as the history and the log show it: "Sep 3 · 07:00", in the reader's own time. */
export function when(moment: string): string {
  const at = new Date(moment);
  return `${dayFormat.format(at)} · ${timeFormat.format(at)}`;
}

/** The time of a moment, in the reader's own time: "07:00". */
export function clockTime(moment: string): string {
  return timeFormat.format(new Date(moment));
}

/** "1st", "2nd", "3rd", "11th". */
export function ordinal(n: number): string {
  const tens = n % 100;
  const suffix = tens >= 11 && tens <= 13 ? 'th' : ({ 1: 'st', 2: 'nd', 3: 'rd' } as Record<number, string>)[n % 10] ?? 'th';
  return `${n}${suffix}`;
}

/** "1 day", "12 days". */
export function dayCount(days: number): string {
  return days === 1 ? '1 day' : `${days} days`;
}

/** A list as a sentence says it: "A", "A and B", "A, B and C". */
export function sentenceList(items: readonly string[]): string {
  return items.length <= 1 ? (items[0] ?? '') : `${items.slice(0, -1).join(', ')} and ${items.at(-1)}`;
}

type Subject = Pick<Reminder, 'subject' | 'kind'>;

/** What a reminder is about, as its kind line says it. */
export function kindLabel(reminder: Subject): string {
  if (reminder.subject === 'review') {
    return 'Review overdue';
  }

  return reminder.kind === 'certificate' ? 'Certificate' : reminder.kind === 'secret' ? 'Secret' : 'Watched date';
}

/** The short word the record plate's tag uses: "cert", "secret", "date", "review". */
export function shortKind(reminder: Subject): string {
  return reminder.subject === 'review' ? 'review' : reminder.kind === 'certificate' ? 'cert' : reminder.kind === 'secret' ? 'secret' : 'date';
}

export function kindIcon(reminder: Subject): IconName {
  return reminder.subject === 'review' ? 'clock' : reminder.kind === 'certificate' ? 'cert' : reminder.kind === 'secret' ? 'key' : 'cal';
}

/** A window as people say it: "30 days", "on the day" (or "expired", once the date has passed). */
export function windowLabel(window: number, expired = false): string {
  return window > 0 ? `${window} days` : expired ? 'expired' : 'on the day';
}

/** The windows, longest first, then the day itself (0). */
export function ladderWindows(windows: readonly number[]): number[] {
  return [...new Set(windows.filter((w) => w > 0))].sort((a, b) => b - a).concat(0);
}

/** One step of the ladder: its window ("90", or "Expires"), its lamp, and what happened there or will. */
export interface LadderStop {
  readonly label: string;
  /** The label is a number of days (drawn with a small "d"). */
  readonly days: boolean;
  readonly state: '' | 'sent' | 'ack' | 'next' | 'skip' | 'end' | 'end sent';
  readonly sub: string;
}

/** Where today is on the ladder (0 to 1), and what the needle says. */
export interface LadderNeedle {
  readonly pos: number;
  readonly key: string;
  readonly value: string;
  readonly side: '' | 'left' | 'right';
}

export interface Ladder {
  readonly stops: readonly LadderStop[];
  readonly needle: LadderNeedle | null;
  /** The whole ladder in words, for screen readers. */
  readonly spoken: string;
}

function sentAt(events: readonly ReminderEvent[], window: number): ReminderEvent | undefined {
  return events.find((e) => e.kind === 'sent' && e.window === window);
}

/**
 * A reminder's window ladder (the 5 samples' new shape): for a date, a stop for each window and one for the day itself,
 * each lit solid once its reminder went, amber where someone acknowledged it, marked as the next one, as not sent (a
 * window that passed before the item had a reminder), or with its day; for a review, its due date, its first and latest
 * reminders and the next. The needle marks today, inside its step.
 */
export function ladderOf(reminder: Reminder, windows: readonly number[], today: string): Ladder {
  const stops = reminder.subject === 'review' ? reviewStops(reminder) : expiryStops(reminder, windows, today);
  const needle = reminder.state === 'closed' ? null : needleOf(reminder, windows, today, stops.length);
  const said = stops.map((s) => `${s.label}${s.days ? ' days' : ''}, ${s.sub}`).join('; ');
  const spoken = `${reminder.subject === 'review' ? 'Overdue review reminders' : 'Reminder windows'}: ${said}.${needle ? ` ${needle.key}, ${needle.value}.` : ''}`;
  return { stops, needle, spoken };
}

function expiryStops(reminder: Reminder, windows: readonly number[], today: string): LadderStop[] {
  const expired = reminder.days < 0;
  return ladderWindows(windows).map((window): LadderStop => {
    const day = addDays(reminder.dueOn, -window);
    const sent = sentAt(reminder.events, window);
    if (window === 0) {
      const label = expired ? 'Expired' : reminder.kind === 'date' ? 'Date' : 'Expires';
      return { label, days: false, state: sent ? 'end sent' : 'end', sub: sent ? `Sent ${formatShortDay(sent.at.slice(0, 10))}` : formatShortDay(reminder.dueOn) };
    }

    const acknowledged = reminder.events.find((e) => e.kind === 'acknowledged' && e.window === window);
    const next = reminder.state !== 'closed' && reminder.next?.window === window;
    if (sent) {
      return { label: String(window), days: true, state: 'sent', sub: `Sent ${formatShortDay(sent.at.slice(0, 10))}` };
    }

    if (acknowledged) {
      return { label: String(window), days: true, state: 'ack', sub: `Acknowledged ${formatShortDay(acknowledged.at.slice(0, 10))}` };
    }

    if (next) {
      return { label: String(window), days: true, state: 'next', sub: `Next · ${formatShortDay(reminder.next!.on)}` };
    }

    return day < today ? { label: String(window), days: true, state: 'skip', sub: 'Not sent' } : { label: String(window), days: true, state: '', sub: formatShortDay(day) };
  });
}

function reviewStops(reminder: Reminder): LadderStop[] {
  const sent = reminder.events.filter((e) => e.kind === 'sent');
  const stops: LadderStop[] = [{ label: 'Due', days: false, state: 'end', sub: formatShortDay(reminder.dueOn) }];
  if (sent.length > 0) {
    stops.push({ label: '1st', days: false, state: 'sent', sub: `Sent ${formatShortDay(sent[0].at.slice(0, 10))}` });
  }

  if (sent.length > 1) {
    const last = sent.at(-1)!;
    stops.push({ label: ordinal(last.ordinal ?? sent.length), days: false, state: 'sent', sub: `Sent ${formatShortDay(last.at.slice(0, 10))}` });
  }

  if (reminder.next && reminder.state !== 'closed') {
    stops.push({ label: 'Next', days: false, state: 'next', sub: formatShortDay(reminder.next.on) });
  }

  return stops;
}

function needleOf(reminder: Reminder, windows: readonly number[], today: string, count: number): LadderNeedle | null {
  if (count < 2) {
    return null;
  }

  let days: string[];
  if (reminder.subject === 'review') {
    days = [reminder.dueOn, ...reminder.events.filter((e) => e.kind === 'sent').map((e) => e.at.slice(0, 10))];
    days = [days[0], ...(days.length > 1 ? [days[1]] : []), ...(days.length > 2 ? [days.at(-1)!] : []), ...(reminder.next ? [reminder.next.on] : [])];
  } else {
    days = ladderWindows(windows).map((w) => addDays(reminder.dueOn, -w));
  }

  let pos = 1;
  if (today <= days[0]) {
    pos = 0;
  } else {
    for (let i = 0; i < days.length - 1; i++) {
      if (today >= days[i] && today < days[i + 1]) {
        pos = (i + daysBetween(days[i], today) / Math.max(1, daysBetween(days[i], days[i + 1]))) / (days.length - 1);
        break;
      }
    }
  }

  const value =
    reminder.subject === 'review'
      ? `${dayCount(reminder.days)} overdue`
      : reminder.days < 0
        ? `${dayCount(-reminder.days)} ago`
        : reminder.days === 0
          ? 'the day'
          : dayCount(reminder.days);
  return { pos, key: reminder.subject === 'expiry' && reminder.days < 0 ? 'Expired' : 'Today', value, side: pos > 0.84 ? 'right' : pos < 0.1 ? 'left' : '' };
}

/** The window an acknowledgement made today would quiet a date until: the next one after the window it is in and any sent. */
export function windowAfterAcknowledging(reminder: Reminder, windows: readonly number[]): number | null {
  const sent = reminder.events.filter((e) => e.kind === 'sent' && e.window !== null).map((e) => e.window!);
  const below = Math.min(reminder.window ?? Infinity, ...sent);
  return ladderWindows(windows).find((w) => w < below) ?? null;
}

/** What acknowledging does, as the dialog says it: a first sentence, and what closes it and who gets its reminders. */
export function acknowledgeWords(reminder: Reminder, windows: readonly number[], repeatDays: number, today: string, recipients: readonly ReminderPerson[], yourEmail: string | null): { lead: string; more: string } {
  if (reminder.subject === 'review') {
    return {
      lead: `Acknowledging quiets this for ${dayCount(repeatDays)}, until ${formatShortDay(addDays(today, repeatDays))}.`,
      more: `Marking ${reminder.name} as reviewed closes it.`,
    };
  }

  const next = windowAfterAcknowledging(reminder, windows);
  if (next === null) {
    return { lead: 'This was its last reminder.', more: 'Acknowledging records what was done; the item closes when its expiry date changes.' };
  }

  const names = recipients.map((p) => (yourEmail && p.email?.toLowerCase() === yourEmail.toLowerCase() ? 'you' : (p.name ?? p.email ?? '')));
  const ordered = [...names.filter((n) => n !== 'you'), ...names.filter((n) => n === 'you')];
  const day = formatShortDay(addDays(reminder.dueOn, -next));
  return {
    lead: next === 0 ? `Acknowledging quiets this until the day it expires, ${day}.` : `Acknowledging quiets this until the ${next}-day reminder on ${day}.`,
    more: `Renewing it (changing its expiry date) closes it.${ordered.length > 0 ? ` Reminders for it go to ${sentenceList(ordered)}.` : ''}`,
  };
}

/** How long an acknowledgement quiets its reminder: "Quiet until the 7-day reminder on Oct 8", "Quiet until it expires on Oct 9". */
export function quietUntil(acknowledgement: Pick<ReminderAcknowledgement, 'quietUntil'>, reminder: Pick<Reminder, 'subject' | 'dueOn'>): string {
  const until = acknowledgement.quietUntil;
  if (!until) {
    return reminder.subject === 'review' ? 'Quiet until it is reviewed' : 'Quiet until its expiry date changes';
  }

  if (reminder.subject === 'review') {
    return `Quiet until ${formatShortDay(until)}`;
  }

  const window = daysBetween(until, reminder.dueOn);
  return window <= 0 ? `Quiet until it expires on ${formatShortDay(reminder.dueOn)}` : `Quiet until the ${window}-day reminder on ${formatShortDay(until)}`;
}

/** An address in a history row, and whether it didn't get the reminder. */
export interface AddressChip {
  readonly email: string;
  readonly failed: boolean;
}

/** One row of a reminder's history: when, what happened, and what it says. */
export interface HistoryRow {
  readonly when: string;
  readonly event: string;
  readonly tone: '' | 'fail' | 'retry' | 'ack' | 'closed' | 'next';
  readonly to: readonly AddressChip[];
  readonly who: string | null;
  readonly text: string;
  readonly note: string | null;
  readonly errors: readonly string[];
}

const failed = new Set(['failed', 'gaveUp', 'unconfirmed', 'withdrawn']);

function deliveryError(delivery: ReminderDelivery): string | null {
  switch (delivery.state) {
    case 'failed':
      return `Not delivered to ${delivery.email}: ${delivery.problem ?? 'the relay refused it'}. It will be tried again at the next run.`;
    case 'gaveUp':
      return `Not delivered to ${delivery.email}: ${delivery.problem ?? 'the relay refused it'}. Tried ${delivery.attempts} times; it won’t be tried again.`;
    case 'unconfirmed':
      return `Not confirmed for ${delivery.email}: the server sending it stopped before the relay answered, so it may have arrived.`;
    case 'withdrawn':
      return `Not sent again to ${delivery.email}: everything in it closed first.`;
    case 'pending':
      return delivery.problem ? `Waiting for ${delivery.email}: ${delivery.problem}` : null;
    default:
      return delivery.state === 'delivered' && delivery.attempts > 1 && delivery.problem ? `Not delivered to ${delivery.email} at first: ${delivery.problem}. Tried again at the next run.` : null;
  }
}

/** A reminder's history, oldest first, and (while it is open) when its next reminder goes. */
export function historyOf(reminder: Reminder, recipients: readonly ReminderPerson[], runAt: string): HistoryRow[] {
  const rows: { at: string; row: HistoryRow }[] = [];
  const expired = reminder.days < 0;
  for (const event of reminder.events) {
    if (event.kind === 'sent') {
      const label = reminder.subject === 'review' ? `${ordinal(event.ordinal ?? 1)} reminder` : windowLabel(event.window ?? 0, expired && event.window === 0);
      rows.push({
        at: event.at,
        row: {
          when: when(event.at),
          event: `Sent · ${label}`,
          tone: '',
          to: event.deliveries.map((d) => ({ email: d.email, failed: failed.has(d.state) || (d.state === 'delivered' && d.attempts > 1) })),
          who: null,
          text: event.deliveries.length === 0 ? 'Nobody to send it to.' : '',
          note: null,
          errors: event.deliveries.map(deliveryError).filter((e): e is string => e !== null),
        },
      });
      for (const again of event.deliveries.filter((d) => d.state === 'delivered' && d.attempts > 1 && d.deliveredAt)) {
        rows.push({
          at: again.deliveredAt!,
          row: { when: when(again.deliveredAt!), event: 'Sent again', tone: 'retry', to: [{ email: again.email, failed: false }], who: null, text: `Delivered on the ${ordinal(again.attempts)} try.`, note: null, errors: [] },
        });
      }
    } else if (event.kind === 'acknowledged') {
      const until = quietUntil({ quietUntil: event.quietUntil }, reminder);
      rows.push({ at: event.at, row: { when: when(event.at), event: 'Acknowledged', tone: 'ack', to: [], who: event.by, text: ` · ${until.charAt(0).toLowerCase()}${until.slice(1)}`, note: event.note, errors: [] } });
    } else {
      rows.push({ at: event.at, row: { when: when(event.at), event: 'Closed', tone: 'closed', to: [], who: event.by, text: closedWords(reminder, event.by), note: null, errors: [] } });
    }
  }

  rows.sort((a, b) => a.at.localeCompare(b.at));
  const result = rows.map((r) => r.row);
  if (reminder.state !== 'closed' && reminder.next) {
    const n = recipients.length;
    const what = reminder.subject === 'review' ? 'it is reviewed' : `the ${kindLabel(reminder).toLowerCase()} is renewed`;
    result.push({
      when: `${formatShortDay(reminder.next.on)} · ${runAt}`,
      event: `Next · ${reminder.subject === 'review' ? 'repeat' : windowLabel(reminder.next.window ?? 0, expired)}`,
      tone: 'next',
      to: [],
      who: null,
      text: n === 0 ? 'Nobody gets it: the record has no owner email or internal support contact with an address.' : `Goes to ${n === 1 ? 'the 1 address' : `the same ${n} addresses`}, unless ${what} first.`,
      note: null,
      errors: [],
    });
  }

  return result;
}

/** Why a reminder closed, after the person's name when a person's change closed it. */
function closedWords(reminder: Reminder, by: string | null): string {
  const closed = reminder.closed;
  const who = by ? '' : 'VITALS saw that ';
  switch (closed?.reason) {
    case 'renewed':
      return `${by ? ' changed' : `${who}someone changed`} its expiry date from ${formatShortDay(reminder.dueOn)} to ${closed.changedTo ? formatShortDay(closed.changedTo) : 'another day'}.`;
    case 'reviewed':
      return `${by ? ' marked' : `${who}someone marked`} it as reviewed.`;
    case 'removed':
      return `${by ? ' removed' : `${who}someone removed`} its date from the record.`;
    case 'archived':
      return 'The record was archived.';
    default:
      return 'Its review date moved.';
  }
}

/** The record plate's reminder tag: the soonest open reminder, or the soonest acknowledged one when every open one is. */
export function plateTag(items: readonly Reminder[]): { readonly acknowledged: boolean; readonly text: string } | null {
  const live = items.filter((i) => i.id && i.state !== 'closed').sort((a, b) => a.dueOn.localeCompare(b.dueOn));
  const open = live.find((i) => i.state === 'open');
  const shown = open ?? live[0];
  if (!shown) {
    return null;
  }

  const days = shown.subject === 'review' ? `${shown.days} d over` : `${shown.days} d`;
  return { acknowledged: !open, text: `${shortKind(shown)} · ${days}` };
}
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  780 passed (780)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/api/types.ts client/src/app/reminders/reminder-view.ts client/src/app/reminders/reminders.service.ts client/src/app/shared/icon.ts
git add client/src/app/reminders/reminder-view.spec.ts client/src/app/reminders/reminders.service.spec.ts client/src/app/reminders/testing.ts
git commit -q -F - <<'EOF'
feat(client): reminders' types, service and words: the window ladder, what acknowledging does, a reminder's history, the plate's tag; five icons

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 11: Acknowledge on the dashboard

Decision 106 (spec 5 section 3: "expiring and overdue rows gain 'Acknowledge', and an acknowledged row shows who acknowledged it, when, and the note"; the approved sample `acknowledge.html`). The expiring and review panels gain a last column with Acknowledge for Editors and Administrators (a row already acknowledged shows its note under it, `AcknowledgedNote`). `AcknowledgeDialog` shows what the reminder is about, its ladder (`ReminderLadder`), what acknowledging does and a required note (500 characters, counted), sends it, and says when someone acknowledged or closed it first; the dashboard reloads after. The samples' sizes join `tokens.css`.

**Files:**
- Create: `client/src/app/reminders/acknowledge-dialog.ts`, `client/src/app/reminders/acknowledged-note.ts`, `client/src/app/reminders/reminder-ladder.ts`
- Modify: `client/src/app/dashboard/dashboard-page.html`, `client/src/app/dashboard/dashboard-page.ts`, `client/src/app/dashboard/expiring-panel.ts`, `client/src/app/dashboard/review-panel.ts`, `client/src/styles/tokens.css`
- Test: `client/src/app/dashboard/dashboard-page.spec.ts`, `client/src/app/dashboard/testing.ts`, `client/src/app/reminders/acknowledge-dialog.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/reminders/acknowledge-dialog.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { AcknowledgeDialog, type AcknowledgeTarget, findReminder } from './acknowledge-dialog';
import { ReminderLadder } from './reminder-ladder';
import { ladderOf } from './reminder-view';
import { CERT_ITEM, HARBOR, TLS_REMINDER, TODAY, harborReminders, harborTls } from './testing';

const target: AcknowledgeTarget = {
  recordId: HARBOR,
  recordName: 'Harbor HR',
  systemName: 'Harbor HR',
  component: false,
  subject: 'expiry',
  fieldKey: 'certificates',
  itemId: CERT_ITEM,
  dueOn: '2026-10-15',
};

describe('AcknowledgeDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(t: AcknowledgeTarget = target, you: string | null = 'marcus.lee@riverton.example') {
    const fixture = TestBed.createComponent(AcknowledgeDialog);
    fixture.componentRef.setInput('you', you);
    fixture.detectChanges();
    const opened = fixture.componentInstance.open(t);
    return { fixture, opened, element: fixture.nativeElement as HTMLElement };
  }

  it('finds the reminder by its id, or by its subject', () => {
    const reminders = harborReminders();

    expect(findReminder(reminders, { ...target, reminderId: TLS_REMINDER })?.name).toBe('harbor.riverton.example (TLS)');
    expect(findReminder(reminders, target)?.id).toBe(TLS_REMINDER);
    expect(findReminder(reminders, { ...target, dueOn: '2026-10-16' })).toBeUndefined();
  });

  it('shows the item, its ladder and what acknowledging does', async () => {
    const { fixture, opened, element } = await open();
    expect(words(element.querySelector('.modal__body'))).toBe('Loading its reminders…');
    http.expectOne(`/api/v1/records/${HARBOR}/reminders`).flush(harborReminders());
    await opened;
    fixture.detectChanges();

    expect(words(element.querySelector('h2'))).toBe('Acknowledge reminder');
    expect(words(element.querySelector('.ackitem'))).toBe('Certificate harbor.riverton.example (TLS) Harbor HR · Expires Oct 15, 2026 Warning 12 d');
    expect(element.querySelector('.ladder')?.getAttribute('aria-label')).toBe(ladderOf(harborTls(), [90, 30, 7], TODAY).spoken);
    expect(words(element.querySelector('.ackwhat'))).toBe(
      'Acknowledging quiets this until the 7-day reminder on Oct 8. Renewing it (changing its expiry date) closes it. Reminders for it go to Dana Whitfield, HRIS Team, Priya Raman and you.',
    );
    expect(element.querySelector('#ack-note')?.getAttribute('placeholder')).toContain('RITM0041877');
  });

  it('needs a note, and says what the API refused', async () => {
    const { fixture, opened, element } = await open();
    http.expectOne(`/api/v1/records/${HARBOR}/reminders`).flush(harborReminders());
    await opened;
    fixture.detectChanges();

    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    expect(words(element.querySelector('.ferror'))).toBe('Say what was done, or what happens next.');
    expect(element.querySelector('#ack-note')?.getAttribute('aria-invalid')).toBe('true');
    http.expectNone({ method: 'POST' });

    const note = element.querySelector<HTMLTextAreaElement>('#ack-note')!;
    note.value = 'Renewal requested.';
    note.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(words(element.querySelector('.counter'))).toBe('18 / 500');
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    http
      .expectOne({ method: 'POST', url: '/api/v1/reminders/acknowledge' })
      .flush({ title: 'There is no reminder for this date: it has changed, or is further off than the first reminder window.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(words(element.querySelector('.note--err'))).toBe('There is no reminder for this date: it has changed, or is further off than the first reminder window.');
    expect(element.querySelector('dialog')?.hasAttribute('open')).toBe(true);
    expect(show).not.toHaveBeenCalled();
  });

  it('says so when there is nothing to acknowledge any more', async () => {
    const { fixture, opened, element } = await open({ ...target, dueOn: '2027-02-14' });
    http.expectOne(`/api/v1/records/${HARBOR}/reminders`).flush(harborReminders());
    await opened;
    fixture.detectChanges();

    expect(words(element.querySelector('.note--err'))).toBe('There is nothing to acknowledge for this any more: its date changed, or the record was reviewed.');
    expect(element.querySelector('button[type="submit"]')).toBeNull();
  });
});

describe('ReminderLadder', () => {
  it('draws each stop with its lamp, and the needle at today', () => {
    TestBed.configureTestingModule({});
    const fixture = TestBed.createComponent(ReminderLadder);
    fixture.componentRef.setInput('ladder', ladderOf(harborTls(), [90, 30, 7], TODAY));
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect([...element.querySelectorAll('.ladder__stop')].map((s) => `${s.className.replace('ladder__stop', '').trim()}: ${words(s)}`)).toEqual([
      'is-sent: 90 d Sent Sep 3',
      'is-sent: 30 d Sent Sep 15',
      'is-next: 7 d Next · Oct 8',
      'is-end: Expires Oct 15',
    ]);
    expect(words(element.querySelector('.ladder__needle'))).toBe('Today 12 days');
    expect(element.querySelector('.ladder')?.getAttribute('role')).toBe('img');
  });
});
~~~~

In `client/src/app/dashboard/testing.ts`, replace:

~~~~ts

export const expiringItems: DashboardExpiringItem[] = [
  expiring({ record: managementConsole, kind: 'certificate', name: 'keystone-mgmt.corp.riverton.example', daysLeft: 6, owner: 'Ana Okafor' }),
  expiring({ record: harbor, name: 'harbor.riverton.example (TLS)', daysLeft: 12, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
  expiring({ record: feed, kind: 'secret', fieldKey: 'secrets', name: 'svc_harbor_sftp', daysLeft: 28, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
];

~~~~

with:

~~~~ts

export const expiringItems: DashboardExpiringItem[] = [
  expiring({ record: managementConsole, kind: 'certificate', name: 'keystone-mgmt.corp.riverton.example', daysLeft: 6, owner: 'Ana Okafor' }),
  expiring({ record: harbor, name: 'harbor.riverton.example (TLS)', itemId: 'd1000000-0000-7000-8000-000000000001', daysLeft: 12, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
  expiring({ record: feed, kind: 'secret', fieldKey: 'secrets', name: 'svc_harbor_sftp', daysLeft: 28, owner: 'Dana Whitfield', contact: 'HRIS Team' }),
];

~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { DashboardPage } from './dashboard-page';
import { ERP, KEYSTONE, NOW, dashboard, emptyDashboard } from './testing';

const editor: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };
~~~~

with:

~~~~ts
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { DashboardPage } from './dashboard-page';
import { CERT_ITEM, HARBOR, acknowledgedEvent, harborReminders, harborTls } from '../reminders/testing';
import { ERP, KEYSTONE, NOW, dashboard, emptyDashboard } from './testing';

const editor: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
    const expiring = panel(page, 'Expiring soon');
    expect(words(expiring.querySelector('.count'))).toBe('3');
    expect(rows(expiring)).toEqual([
      'Critical 6 d , 6 days left Certificate keystone-mgmt.corp.riverton.example Keystone Access › Management console Oct 9, 2026 Ana Okafor',
      'Warning 12 d , 12 days left Certificate harbor.riverton.example (TLS) Harbor HR Oct 15, 2026 Dana Whitfield HRIS Team',
      'Warning 28 d , 28 days left Secret svc_harbor_sftp Harbor HR › Payroll export feed Oct 31, 2026 Dana Whitfield HRIS Team',
    ]);
    expect(expiring.querySelector('.q-where a')?.getAttribute('href')).toBe(`/systems/${KEYSTONE}`);
    expect(words(expiring.querySelector('.pfoot'))).toContain('3 items');
~~~~

with:

~~~~ts
    const expiring = panel(page, 'Expiring soon');
    expect(words(expiring.querySelector('.count'))).toBe('3');
    expect(rows(expiring)).toEqual([
      'Critical 6 d , 6 days left Certificate keystone-mgmt.corp.riverton.example Keystone Access › Management console Oct 9, 2026 Ana Okafor Acknowledge keystone-mgmt.corp.riverton.example',
      'Warning 12 d , 12 days left Certificate harbor.riverton.example (TLS) Harbor HR Oct 15, 2026 Dana Whitfield HRIS Team Acknowledge harbor.riverton.example (TLS)',
      'Warning 28 d , 28 days left Secret svc_harbor_sftp Harbor HR › Payroll export feed Oct 31, 2026 Dana Whitfield HRIS Team Acknowledge svc_harbor_sftp',
    ]);
    expect(expiring.querySelector('.q-where a')?.getAttribute('href')).toBe(`/systems/${KEYSTONE}`);
    expect(words(expiring.querySelector('.pfoot'))).toContain('3 items');
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
    const review = panel(page, 'Needs review');
    expect(words(review.querySelector('.panel__meta'))).toBe('Review cycle by class: A 90 days · B 180 · C and D 365');
    expect(rows(review)).toEqual([
      'Overdue 122 d , 122 days overdue A Permit Portal 122 days overdue Jordan Castillo Mar 5, 2026 212 days · cycle 90',
      'Age 262 d , not reviewed in 262 days C Riverton ERP Due Jan 14, 2027 · in 103 days No owner Never · added Jan 14, 2026 262 days · cycle 365',
    ]);
    expect(review.querySelector('.gauge__over')).not.toBeNull();
~~~~

with:

~~~~ts
    const review = panel(page, 'Needs review');
    expect(words(review.querySelector('.panel__meta'))).toBe('Review cycle by class: A 90 days · B 180 · C and D 365');
    expect(rows(review)).toEqual([
      'Overdue 122 d , 122 days overdue A Permit Portal 122 days overdue Jordan Castillo Mar 5, 2026 212 days · cycle 90 Acknowledge Permit Portal’s review',
      'Age 262 d , not reviewed in 262 days C Riverton ERP Due Jan 14, 2027 · in 103 days No owner Never · added Jan 14, 2026 262 days · cycle 365',
    ]);
    expect(review.querySelector('.gauge__over')).not.toBeNull();
~~~~

In `client/src/app/dashboard/dashboard-page.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(page.querySelectorAll('section.panel tbody tr').length).toBeGreaterThan(0);
  });
});
~~~~

with:

~~~~ts
    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(page.querySelectorAll('section.panel tbody tr').length).toBeGreaterThan(0);
  });

  it('gives Editors Acknowledge on expiring items and overdue reviews, and shows an acknowledged item’s note to everyone', async () => {
    const acknowledged = { id: 'r-1', acknowledgement: { by: 'Ana Okafor', at: '2026-10-02T21:40:00Z', note: 'New certificate requested from the internal CA.', quietUntil: '2026-10-09' } };
    const answer = dashboard();
    const items = [{ ...answer.expiring.items[0], reminder: acknowledged }, ...answer.expiring.items.slice(1)];
    const { page } = await render(dashboard({ expiring: { ...answer.expiring, items } }));

    const expiring = panel(page, 'Expiring soon');
    expect([...expiring.querySelectorAll('.col-act button')].map((b) => words(b))).toEqual(['Acknowledge harbor.riverton.example (TLS)', 'Acknowledge svc_harbor_sftp']);
    expect(words(expiring.querySelector('.ackrow'))).toBe(
      `Acknowledged Ana Okafor , ${new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' }).format(new Date('2026-10-02T21:40:00Z'))} at ${new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date('2026-10-02T21:40:00Z'))} · Quiet until it expires on Oct 9 New certificate requested from the internal CA.`,
    );
    expect(expiring.querySelector('tr.has-ack')).not.toBeNull();
    expect([...panel(page, 'Needs review').querySelectorAll('.col-act button')].map((b) => words(b))).toEqual(['Acknowledge Permit Portal’s review']);
  });

  it('gives Readers no Acknowledge', async () => {
    user.set(reader);
    const { page } = await render();

    expect(page.querySelectorAll('.col-act')).toHaveLength(0);
  });

  it('opens the Acknowledge dialog on the item, and asks again once it is acknowledged', async () => {
    const { fixture, page } = await render();
    panel(page, 'Expiring soon').querySelectorAll<HTMLButtonElement>('.col-act button')[1].click();
    await fixture.whenStable();

    const reminders = http.expectOne(`/api/v1/records/${HARBOR}/reminders`);
    reminders.flush(harborReminders());
    await fixture.whenStable();
    fixture.detectChanges();
    const dialog = page.querySelector('app-acknowledge-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(words(dialog.querySelector('.ackitem'))).toBe('Certificate harbor.riverton.example (TLS) Harbor HR · Expires Oct 15, 2026 Warning 12 d');

    const note = dialog.querySelector<HTMLTextAreaElement>('#ack-note')!;
    note.value = 'Renewal requested through the PKI form.';
    note.dispatchEvent(new Event('input'));
    dialog.querySelector('form')!.dispatchEvent(new Event('submit'));
    const post = http.expectOne({ method: 'POST', url: '/api/v1/reminders/acknowledge' });
    expect(post.request.body).toEqual({ recordId: HARBOR, subject: 'expiry', fieldKey: 'certificates', itemId: CERT_ITEM, dueOn: '2026-10-15', note: 'Renewal requested through the PKI form.' });
    post.flush(harborTls({ state: 'acknowledged', events: [acknowledgedEvent('2026-10-03T14:31:00Z', 'Marcus Lee', 'Renewal requested through the PKI form.', '2026-10-08', 30)] }));
    await new Promise((done) => setTimeout(done));
    TestBed.tick();
    request().flush(dashboard());
    await fixture.whenStable();

    expect(dialog.hasAttribute('open')).toBe(false);
    expect(show).toHaveBeenCalledWith('Acknowledged. Quiet until the 7-day reminder on Oct 8.');
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./acknowledge-dialog"
✘ [ERROR] Could not resolve "./reminder-ladder"
✘ [ERROR] TS18046: 'fixture.componentInstance' is of type 'unknown'. 
✘ [ERROR] TS2307: Cannot find module './acknowledge-dialog' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The ladder, the dialog and the panels' column**

In `client/src/styles/tokens.css`, replace:

~~~~css
  --gauge-h: 8px;
  --gap-k: 96px;
}
~~~~

with:

~~~~css
  --gauge-h: 8px;
  --gap-k: 96px;
}

/* Sub-project 5b sizes, from the same samples: the window ladder, the Acknowledge column, a reminder's history, the
   Reminder settings page and the Reminders log. */
:root {
  --ladder-h: 8px;
  --needle-h: 30px;
  --ladder-lbl-h: 44px;
  --lamp-lg: 12px;
  --ladder-max: 640px;
  --col-act: 136px;
  --rlog-when: 120px;
  --rlog-what: 128px;
  --settings-form-w: 680px;
  --splate-k: 96px;
  --port-w: 112px;
  --wadd-w: 88px;
  --time-w: 148px;
  --col-when: 84px;
  --col-ev: 168px;
  --col-state: 220px;
}
~~~~

Create `client/src/app/reminders/reminder-ladder.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { Ladder } from './reminder-view';

/**
 * The window ladder (the 5 samples' new shape): a reminder's windows as a stepped scale, 90, 30 and 7 days then the
 * date (or, for an overdue review, its due date, its reminders so far and the next), each with a lamp: solid when that
 * reminder went, amber when someone acknowledged it, dashed when it is still to come. The needle marks today inside its
 * step. Steps are equal, not to scale: what matters is which window an item is in. Screen readers hear it as one line.
 */
@Component({
  selector: 'app-reminder-ladder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ladder" [class.ladder--sm]="small()" [class.ladder--bare]="!ladder().needle" role="img" [attr.aria-label]="ladder().spoken">
      <div class="ladder__track">
        @if (ladder().needle; as needle) {
          <span class="ladder__needle" [class.is-right]="needle.side === 'right'" [class.is-left]="needle.side === 'left'" [style.--pos]="needle.pos" aria-hidden="true">
            <b>{{ needle.key }} <span>{{ needle.value }}</span></b><i></i>
          </span>
        }
        <div class="ladder__rail" aria-hidden="true">
          @if (ladder().needle; as needle) {
            <span class="ladder__past" [style.--at.%]="needle.pos * 100"></span>
          }
        </div>
        <div class="ladder__stops" aria-hidden="true">
          @for (stop of ladder().stops; track $index) {
            <span class="ladder__stop" [class]="stateClasses(stop.state)" [style.--p]="position($index)">
              <span class="ladder__w">{{ stop.label }}@if (stop.days) {<small>d</small>}</span>
              <span class="ladder__s">{{ stop.sub }}</span>
            </span>
          }
        </div>
      </div>
    </div>
  `,
  styles: `
    .ladder { padding: 0 var(--s-3); }
    .ladder__track { position: relative; padding-top: var(--needle-h); }
    .ladder__rail { position: relative; height: var(--ladder-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-panel); }
    .ladder__past {
      position: absolute; left: 0; top: 0; bottom: 0; width: var(--at, 0%); border-right: var(--line) solid var(--c-steel);
      background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), transparent var(--line) var(--hatch));
    }
    .ladder__stops { position: relative; height: var(--ladder-lbl-h); }
    .ladder__stop {
      position: absolute; top: 0; left: calc(var(--p, 0) * 100%); transform: translateX(-50%);
      display: flex; flex-direction: column; align-items: center; gap: var(--s-0); padding-top: var(--s-2); text-align: center; white-space: nowrap;
    }
    .ladder__stop::before {
      content: ''; position: absolute; top: calc(-1 * (var(--ladder-h) + var(--lamp-lg)) / 2 - var(--line)); left: 50%; margin-left: calc(-1 * var(--lamp-lg) / 2);
      width: var(--lamp-lg); height: var(--lamp-lg); box-sizing: border-box; border: var(--line-2) dashed var(--c-steel); border-radius: var(--r-1); background: var(--c-raised);
    }
    .ladder__stop:first-child { transform: translateX(calc(-1 * var(--lamp-lg) / 2)); align-items: flex-start; text-align: left; }
    .ladder__stop:first-child::before { left: 0; margin-left: 0; }
    .ladder__stop:last-child { transform: translateX(calc(-100% + var(--lamp-lg) / 2)); align-items: flex-end; text-align: right; }
    .ladder__stop:last-child::before { left: auto; right: 0; margin-left: 0; }
    .ladder__w { font: 700 var(--fs-lg)/1 var(--f-label); font-variant-numeric: tabular-nums; letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .ladder__w small { font-size: var(--fs-xs); margin-left: var(--s-0); text-transform: none; }
    .ladder__s { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.3; }
    .is-sent::before { border-style: solid; border-color: var(--c-ink); background: var(--c-ink); }
    .is-ack::before { border-style: solid; border-color: var(--c-amber-line); background: var(--c-amber); }
    .is-next .ladder__s { color: var(--c-ink); font-weight: 600; }
    .is-end::before { border-style: solid; border-color: var(--c-red); background: var(--c-red-soft); }
    .is-end .ladder__w { color: var(--c-red); }
    .is-end.is-sent::before { background: var(--c-red); }
    .is-skip::before { border-style: solid; border-color: var(--c-hairline-strong); background: repeating-linear-gradient(-45deg, var(--c-hairline-strong) 0 var(--line), var(--c-raised) var(--line) var(--s-1)); }
    .is-skip .ladder__w { color: var(--c-steel); }
    .ladder__needle { position: absolute; top: 0; left: calc(var(--pos, 0) * 100%); transform: translateX(-50%); display: flex; flex-direction: column; align-items: center; pointer-events: none; z-index: 1; }
    .ladder__needle.is-right { transform: translateX(calc(-100% + var(--line))); align-items: flex-end; }
    .ladder__needle.is-left { transform: translateX(calc(-1 * var(--line))); align-items: flex-start; }
    .ladder__needle b {
      display: inline-flex; gap: var(--s-1); align-items: baseline; white-space: nowrap; padding: var(--s-0) var(--s-2); background: var(--c-block); color: var(--c-on-block);
      border-radius: var(--r-1); font: 700 var(--fs-3xs)/1.4 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase;
    }
    .ladder__needle b span { font: 500 var(--fs-mono-sm)/1.2 var(--f-mono); letter-spacing: 0; text-transform: none; }
    .ladder__needle i { width: var(--line-2); height: calc(var(--ladder-h) + var(--s-3)); background: var(--c-block); }
    .ladder--sm .ladder__w { font-size: var(--fs-md); }
    .ladder--bare .ladder__track { padding-top: var(--s-3); }
    @media (max-width: 520px) { .ladder__s { font-size: var(--fs-2xs); } }
    @media (forced-colors: active) { .ladder__stop::before, .ladder__past, .ladder__needle b, .ladder__needle i { forced-color-adjust: none; } }
  `,
})
export class ReminderLadder {
  readonly ladder = input.required<Ladder>();
  readonly small = input(false);

  private readonly count = computed(() => this.ladder().stops.length);

  protected position(index: number): number {
    return this.count() > 1 ? index / (this.count() - 1) : 0;
  }

  protected stateClasses(state: string): string {
    return ['ladder__stop', ...state.split(' ').filter(Boolean).map((s) => `is-${s}`)].join(' ');
  }
}
~~~~

Create `client/src/app/reminders/acknowledged-note.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { Reminder, ReminderAcknowledgement } from '../api/types';
import { quietUntil } from './reminder-view';

const momentFormat = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/**
 * An acknowledged item (the dashboard sample's tag strip under its row): who acknowledged it and when, how long it stays
 * quiet, and their note.
 */
@Component({
  selector: 'app-acknowledged-note',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="ack">
      <span class="stag stag--ack"><span>Acknowledged</span></span>
      <span class="ack__who"><b>{{ acknowledgement().by }}</b>, {{ moment() }} · <span class="ack__until">{{ until() }}</span></span>
      <p class="ack__note">{{ acknowledgement().note }}</p>
    </div>
  `,
  styles: `
    .ack {
      display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: start;
      padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-left: var(--line-3) solid var(--c-amber);
      border-radius: var(--r-1); background: var(--c-panel); font-size: var(--fs-sm);
    }
    .ack__who b { font-weight: 600; }
    .ack__note { grid-column: 2; color: var(--c-ink); max-width: var(--prose-w); overflow-wrap: anywhere; white-space: pre-line; }
    .ack__note::before { content: '“'; color: var(--c-steel); }
    .ack__note::after { content: '”'; color: var(--c-steel); }
    .ack__until { color: var(--c-steel); }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    @media (max-width: 520px) { .ack { grid-template-columns: minmax(0, 1fr); } .ack__note { grid-column: 1; } }
  `,
})
export class AcknowledgedNote {
  readonly acknowledgement = input.required<ReminderAcknowledgement>();
  readonly reminder = input.required<Pick<Reminder, 'subject' | 'dueOn'>>();

  protected readonly moment = computed(() => {
    const at = new Date(this.acknowledgement().at);
    return `${momentFormat.format(at)} at ${timeFormat.format(at)}`;
  });

  protected readonly until = computed(() => quietUntil(this.acknowledgement(), this.reminder()));
}
~~~~

Create `client/src/app/reminders/acknowledge-dialog.ts`:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { RecordReminders, Reminder } from '../api/types';
import { formatDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { acknowledgeWords, kindIcon, kindLabel, ladderOf, quietUntil } from './reminder-view';
import { ReminderLadder } from './reminder-ladder';
import { MAX_ACK_NOTE, RemindersService } from './reminders.service';

/**
 * What to acknowledge: the record (and its system's name, for the item's "where"), and the reminder's subject as the
 * dashboard or the record page has it; with its id when it has one (an email's link names it).
 */
export interface AcknowledgeTarget {
  readonly recordId: string;
  readonly recordName: string;
  readonly systemName: string;
  readonly component: boolean;
  readonly subject: 'expiry' | 'review';
  readonly fieldKey: string | null;
  readonly itemId: string | null;
  readonly dueOn: string;
  readonly reminderId?: string | null;
}

/** The reminder a target means, among a record's: by its id when it has one, else by its subject. */
export function findReminder(reminders: RecordReminders, target: AcknowledgeTarget): Reminder | undefined {
  return (
    (target.reminderId ? reminders.items.find((i) => i.id === target.reminderId && i.state !== 'closed') : undefined) ??
    reminders.items.find(
      (i) => i.state !== 'closed' && i.subject === target.subject && i.dueOn === target.dueOn && (target.subject === 'review' || (i.fieldKey === target.fieldKey && i.itemId === target.itemId)),
    )
  );
}

/**
 * Acknowledge (the approved sample acknowledge.html's dialog), for Editors: the item with its days tag, its ladder, what
 * acknowledging does (quiet until the next window, or for the overdue repeat; renewing or reviewing closes it; who its
 * reminders go to), and a required note saying what was done. It reads the record's reminders when it opens, so the
 * ladder shows what went. Escape, Close and Cancel close it without acknowledging.
 */
@Component({
  selector: 'app-acknowledge-dialog',
  imports: [Icon, ReminderLadder],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog class="modal" #dialog aria-labelledby="ack-title" [attr.aria-describedby]="reminder() ? 'ack-lead' : null" (close)="closed()">
      <form novalidate (submit)="submit($event)">
        <div class="modal__head">
          <h2 id="ack-title">Acknowledge reminder</h2>
          <button class="btn btn--sm btn--icon btn--quiet" type="button" aria-label="Close" (click)="close()"><app-icon name="x" /></button>
        </div>
        <div class="modal__body">
          @if (reminder(); as r) {
            <div class="ackitem">
              <span class="ackitem__icon" aria-hidden="true"><app-icon [name]="icon()" size="md" /></span>
              <div>
                <span class="kind">{{ kind() }}</span>
                <p [class.ackitem__name]="mono()"><strong>{{ title() }}</strong></p>
                <p class="ackitem__where">{{ where() }}</p>
              </div>
              <span class="dtag" [class.dtag--crit]="tag().tone === 'crit'" [class.dtag--warn]="tag().tone === 'warn'">
                <span class="dtag__k">{{ tag().key }}</span><span class="dtag__v">{{ tag().days }}<small>d</small></span>
              </span>
            </div>
            <div class="field">
              <p class="flabel">{{ r.subject === 'review' ? 'Reminders so far' : 'Its reminders' }}</p>
              <app-reminder-ladder [ladder]="ladder()!" />
            </div>
            <div class="ackwhat">
              <span class="lampbox" aria-hidden="true"></span>
              <div>
                <p><strong id="ack-lead">{{ words()!.lead }}</strong></p>
                <p>{{ words()!.more }}</p>
              </div>
            </div>
            @if (problem(); as problem) {
              <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ problem }}</span></p>
            }
            <div class="field">
              <label class="flabel" for="ack-note">What was done <span class="req" aria-hidden="true">*</span><span class="counter" aria-hidden="true">{{ length() }} / {{ max }}</span></label>
              <textarea
                class="textarea"
                id="ack-note"
                #note
                [maxLength]="max"
                required
                aria-required="true"
                aria-describedby="ack-help ack-err"
                [attr.aria-invalid]="noteError() ? 'true' : null"
                [placeholder]="placeholder()"
                (input)="typed()"
              ></textarea>
              <p class="help" id="ack-help">Required. Saved in the record’s reminders with your name and the time, for everyone who can read the record.</p>
              @if (noteError(); as error) {
                <p class="ferror" id="ack-err"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
              }
            </div>
          } @else if (loadError(); as error) {
            <p class="note note--err" role="alert"><app-icon name="alert" /><span>{{ error }}</span></p>
          } @else {
            <p class="muted" role="status">Loading its reminders…</p>
          }
        </div>
        <div class="modal__foot">
          <button class="btn" type="button" (click)="close()">Cancel</button>
          @if (reminder()) {
            <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null">
              @if (saving()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Acknowledging…
              } @else {
                <app-icon name="ack" />Acknowledge
              }
            </button>
          }
        </div>
      </form>
    </dialog>
  `,
  styles: `
    .ackitem {
      display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center;
      padding: var(--s-3) var(--s-4); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); background: var(--c-panel);
    }
    .ackitem__icon {
      display: grid; place-items: center; width: var(--cls-md); height: var(--cls-md);
      border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-raised);
    }
    .ackitem__name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
    .ackitem__where { font-size: var(--fs-sm); color: var(--c-steel); }
    .ackwhat {
      display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-2) var(--s-3); align-items: start;
      padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left: var(--line-3) solid var(--c-amber);
      border-radius: var(--r-1); background: var(--c-amber-soft); font-size: var(--fs-md);
    }
    .lampbox { margin-top: var(--s-1); width: var(--s-3); height: var(--s-3); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .ackwhat p + p { margin-top: var(--s-1); color: var(--c-steel); font-size: var(--fs-sm); }
    @media (max-width: 700px) {
      .ackitem { grid-template-columns: auto minmax(0, 1fr); }
      .ackitem > :last-child { grid-column: 1 / -1; justify-self: start; }
    }
    @media (forced-colors: active) { .lampbox { forced-color-adjust: none; } }
  `,
})
export class AcknowledgeDialog {
  private readonly reminders = inject(RemindersService);
  private readonly toasts = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly note = viewChild<ElementRef<HTMLTextAreaElement>>('note');

  /** The signed-in person's address, so the dialog can say "and you" among who gets the reminders. */
  readonly you = input<string | null>(null);

  /** The reminder was acknowledged: as it stands now. */
  readonly acknowledged = output<Reminder>();

  protected readonly max = MAX_ACK_NOTE;
  private readonly target = signal<AcknowledgeTarget | null>(null);
  private readonly record = signal<RecordReminders | null>(null);
  protected readonly reminder = computed(() => {
    const record = this.record();
    const target = this.target();
    return record && target ? (findReminder(record, target) ?? null) : null;
  });

  protected readonly loadError = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly noteError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly length = signal(0);

  protected readonly icon = computed(() => kindIcon(this.reminder()!));
  protected readonly kind = computed(() => kindLabel(this.reminder()!));
  protected readonly mono = computed(() => this.reminder()?.kind === 'certificate' || this.reminder()?.kind === 'secret');
  protected readonly title = computed(() => (this.reminder()!.subject === 'review' ? `${this.reminder()!.name} needs its review` : this.reminder()!.name));
  protected readonly where = computed(() => {
    const r = this.reminder()!;
    const t = this.target()!;
    const place = t.component ? `${t.systemName} › ${t.recordName}` : t.systemName;
    return r.subject === 'review' ? `${place} · Due ${formatDay(r.dueOn)}` : `${place} · ${r.days < 0 ? 'Expired' : 'Expires'} ${formatDay(r.dueOn)}`;
  });

  protected readonly tag = computed(() => {
    const r = this.reminder()!;
    if (r.subject === 'review') {
      return { key: 'Overdue', days: r.days, tone: 'crit' };
    }

    if (r.days < 0) {
      return { key: 'Expired', days: -r.days, tone: 'crit' };
    }

    return { key: r.days <= 7 ? 'Critical' : r.days <= 30 ? 'Warning' : 'Upcoming', days: r.days, tone: r.days <= 7 ? 'crit' : r.days <= 30 ? 'warn' : '' };
  });

  protected readonly ladder = computed(() => {
    const record = this.record();
    return record && this.reminder() ? ladderOf(this.reminder()!, record.windows, record.today) : null;
  });

  protected readonly words = computed(() => {
    const record = this.record();
    return record && this.reminder() ? acknowledgeWords(this.reminder()!, record.windows, record.overdueRepeatDays, record.today, record.recipients, this.you()) : null;
  });

  protected readonly placeholder = computed(() => {
    const r = this.reminder();
    return r?.subject === 'review'
      ? 'For example: Jordan reviews it with the Applications Team on Monday.'
      : r?.kind === 'secret'
        ? 'For example: New secret requested from the vendor, ticket NW-58812. The vault and the job get it Oct 20.'
        : r?.kind === 'date'
          ? 'For example: Renewal quote received; purchasing has the order.'
          : 'For example: Renewal requested through the PKI form, RITM0041877. The F5 team installs it Oct 9.';
  });

  /** Opens the dialog for a reminder, reading the record's reminders first. */
  async open(target: AcknowledgeTarget): Promise<void> {
    this.target.set(target);
    this.record.set(null);
    this.loadError.set(null);
    this.problem.set(null);
    this.noteError.set(null);
    this.length.set(0);
    this.dialog().nativeElement.showModal();
    try {
      const record = await this.reminders.forRecord(target.recordId);
      this.record.set(record);
      if (!findReminder(record, target)) {
        this.loadError.set('There is nothing to acknowledge for this any more: its date changed, or the record was reviewed.');
        return;
      }

      // The note box exists once the reminder is shown.
      queueMicrotask(() => this.note()?.nativeElement.focus());
    } catch (error) {
      this.loadError.set(loadFailure(error));
    }
  }

  protected typed(): void {
    this.length.set(this.note()?.nativeElement.value.length ?? 0);
    if (this.note()?.nativeElement.value.trim()) {
      this.noteError.set(null);
    }
  }

  protected close(): void {
    if (!this.saving()) {
      this.dialog().nativeElement.close();
    }
  }

  protected closed(): void {
    this.target.set(null);
    this.record.set(null);
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    const target = this.target();
    const reminder = this.reminder();
    const note = this.note()?.nativeElement;
    if (this.saving() || !target || !reminder || !note) {
      return;
    }

    if (!note.value.trim()) {
      this.noteError.set('Say what was done, or what happens next.');
      note.focus();
      return;
    }

    this.saving.set(true);
    this.problem.set(null);
    try {
      const done = await this.reminders.acknowledge({
        recordId: target.recordId,
        subject: reminder.subject,
        fieldKey: reminder.fieldKey,
        itemId: reminder.itemId,
        dueOn: reminder.dueOn,
        note: note.value,
      });
      this.saving.set(false);
      this.dialog().nativeElement.close();
      const last = done.events.filter((e) => e.kind === 'acknowledged').at(-1);
      this.toasts.show(`Acknowledged. ${last ? quietUntil(last, done) : 'Quiet until its next reminder'}.`);
      this.acknowledged.emit(done);
    } catch (error) {
      const errors = validationErrors(error);
      if (errors?.['note']) {
        this.noteError.set(errors['note'][0]);
        note.focus();
      } else {
        this.problem.set(error instanceof HttpErrorResponse && error.status === 409 ? (error.error?.title ?? actionFailure(error, 'acknowledge reminders')) : actionFailure(error, 'acknowledge reminders'));
      }
    } finally {
      this.saving.set(false);
    }
  }
}
~~~~

In `client/src/app/dashboard/expiring-panel.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardExpiringItem } from '../api/types';
import { Icon } from '../shared/icon';
import { ITEMS, expiringView, systemLink } from './dashboard-view';
import { PanelEmpty } from './panel-empty';
~~~~

with:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardExpiringItem } from '../api/types';
import type { AcknowledgeTarget } from '../reminders/acknowledge-dialog';
import { AcknowledgedNote } from '../reminders/acknowledged-note';
import { Icon } from '../shared/icon';
import { ITEMS, expiringView, systemLink } from './dashboard-view';
import { PanelEmpty } from './panel-empty';
~~~~

In `client/src/app/dashboard/expiring-panel.ts`, replace:

~~~~ts
/**
 * Expiring soon (sub-project 5 spec 3 "5a"; the sample's first panel): certificates, secrets and watched dates that
 * expire within 90 days or have expired, soonest first, each with its days tag, what and where it is (its system, and
 * its component), its date and who to contact. Acknowledge comes with reminders (5b), in a column of its own.
 */
@Component({
  selector: 'app-expiring-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-expiring" [attr.aria-busy]="busy()">
~~~~

with:

~~~~ts
/**
 * Expiring soon (sub-project 5 spec 3 "5a"; the sample's first panel): certificates, secrets and watched dates that
 * expire within 90 days or have expired, soonest first, each with its days tag, what and where it is (its system, and
 * its component), its date and who to contact. Editors acknowledge an item from its row (sub-project 5b), and an
 * acknowledged item shows who acknowledged it, when, and their note, under its row.
 */
@Component({
  selector: 'app-expiring-panel',
  imports: [AcknowledgedNote, Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-expiring" [attr.aria-busy]="busy()">
~~~~

In `client/src/app/dashboard/expiring-panel.ts`, replace:

~~~~ts
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr><th scope="col" class="col-days">Days left</th><th scope="col">What and where</th><th scope="col">Date</th><th scope="col">Contact</th></tr>
            </thead>
            <tbody>
              @for (row of rows(); track $index) {
                <tr>
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'" [class.dtag--warn]="row.view.tag.tone === 'warn'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
~~~~

with:

~~~~ts
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr>
                <th scope="col" class="col-days">Days left</th><th scope="col">What and where</th><th scope="col">Date</th><th scope="col">Contact</th>
                @if (canEdit()) {
                  <th scope="col" class="col-act"><span class="sr-only">Acknowledge</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track $index) {
                <tr [class.has-ack]="row.item.reminder?.acknowledgement">
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'" [class.dtag--warn]="row.view.tag.tone === 'warn'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
~~~~

In `client/src/app/dashboard/expiring-panel.ts`, replace:

~~~~ts
                      }
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
~~~~

with:

~~~~ts
                      }
                    </div>
                  </td>
                  @if (canEdit()) {
                    <td class="col-act">
                      @if (!row.item.reminder?.acknowledgement) {
                        <button class="btn btn--sm" type="button" (click)="acknowledge.emit(target(row.item))">
                          <app-icon name="ack" size="xs" />Acknowledge<span class="sr-only"> {{ row.item.name }}</span>
                        </button>
                      }
                    </td>
                  }
                </tr>
                @if (row.item.reminder?.acknowledgement; as acknowledgement) {
                  <tr class="ackrow">
                    <td class="ackrow__pad"></td>
                    <td [attr.colspan]="canEdit() ? 4 : 3"><app-acknowledged-note [acknowledgement]="acknowledgement" [reminder]="{ subject: 'expiry', dueOn: row.item.expiresOn }" /></td>
                  </tr>
                }
              }
            </tbody>
          </table>
~~~~

In `client/src/app/dashboard/expiring-panel.ts`, replace:

~~~~ts
    .q-where a:hover { color: var(--c-link); }
    .noowner { color: var(--c-steel); font-style: italic; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    @media (max-width: 700px) { .col-days { width: 100%; } }
    @media (forced-colors: active) { .sw, .sw--crit, .sw--warn { forced-color-adjust: none; } }
  `,
})
~~~~

with:

~~~~ts
    .q-where a:hover { color: var(--c-link); }
    .noowner { color: var(--c-steel); font-style: italic; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    .col-act { width: var(--col-act); text-align: right; white-space: nowrap; }
    tr.has-ack td { border-bottom: 0; }
    .ackrow td { padding-top: 0; }
    .ackrow td.ackrow__pad { padding: 0; }
    @media (max-width: 700px) {
      .col-days { width: 100%; }
      tr.has-ack { border-bottom: 0; padding-bottom: 0; }
      tr.ackrow { padding-top: var(--s-2); }
      td.ackrow__pad { display: none; }
      td.col-act { width: 100%; text-align: left; padding-top: var(--s-2); }
    }
    @media (forced-colors: active) { .sw, .sw--crit, .sw--warn { forced-color-adjust: none; } }
  `,
})
~~~~

In `client/src/app/dashboard/expiring-panel.ts`, replace:

~~~~ts
  /** A newer page is on its way. */
  readonly busy = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = ITEMS;
  protected readonly systemLink = systemLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: expiringView(item) })));
}
~~~~

with:

~~~~ts
  /** A newer page is on its way. */
  readonly busy = input(false);

  /** Editors acknowledge items from their rows; everyone sees an acknowledged item's note. */
  readonly canEdit = input(false);

  readonly acknowledge = output<AcknowledgeTarget>();
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly noun = ITEMS;
  protected readonly systemLink = systemLink;
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: expiringView(item) })));

  protected target(item: DashboardExpiringItem): AcknowledgeTarget {
    return {
      recordId: item.record.id,
      recordName: item.record.name,
      systemName: item.record.systemName,
      component: item.record.kind === 'component',
      subject: 'expiry',
      fieldKey: item.fieldKey,
      itemId: item.itemId,
      dueOn: item.expiresOn,
      reminderId: item.reminder?.id ?? null,
    };
  }
}
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardReviewItem } from '../api/types';
import { Icon } from '../shared/icon';
import { RECORDS, THRESHOLDS, recordLink, reviewView } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
~~~~

with:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { DashboardReviewItem } from '../api/types';
import type { AcknowledgeTarget } from '../reminders/acknowledge-dialog';
import { AcknowledgedNote } from '../reminders/acknowledged-note';
import { Icon } from '../shared/icon';
import { RECORDS, THRESHOLDS, recordLink, reviewView } from './dashboard-view';
import type { PanelPage } from './expiring-panel';
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
/**
 * Needs review (sub-project 5 spec 3 "5a"; the sample's second panel): records past their review date, most overdue
 * first, then, with the person's threshold ("Also show records not reviewed in 180+ days", saved for them), records not
 * reviewed in that many days, oldest first. Each row shows its age drawn against its class's cycle.
 */
@Component({
  selector: 'app-review-panel',
  imports: [Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-review" [attr.aria-busy]="busy()">
~~~~

with:

~~~~ts
/**
 * Needs review (sub-project 5 spec 3 "5a"; the sample's second panel): records past their review date, most overdue
 * first, then, with the person's threshold ("Also show records not reviewed in 180+ days", saved for them), records not
 * reviewed in that many days, oldest first. Each row shows its age drawn against its class's cycle. Editors acknowledge
 * an overdue review from its row (sub-project 5b), and an acknowledged one shows its note under its row.
 */
@Component({
  selector: 'app-review-panel',
  imports: [AcknowledgedNote, Icon, PanelEmpty, PanelFoot, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="panel" aria-labelledby="q-review" [attr.aria-busy]="busy()">
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr><th scope="col" class="col-days">Status</th><th scope="col">Record</th><th scope="col">Owner</th><th scope="col">Last reviewed</th></tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.item.record.id) {
                <tr>
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
~~~~

with:

~~~~ts
        } @else {
          <table class="tbl tbl--stack">
            <thead>
              <tr>
                <th scope="col" class="col-days">Status</th><th scope="col">Record</th><th scope="col">Owner</th><th scope="col">Last reviewed</th>
                @if (canEdit()) {
                  <th scope="col" class="col-act"><span class="sr-only">Acknowledge</span></th>
                }
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.item.record.id) {
                <tr [class.has-ack]="row.item.reminder?.acknowledgement">
                  <td class="col-days">
                    <span class="dtag" [class.dtag--crit]="row.view.tag.tone === 'crit'">
                      <span class="dtag__k">{{ row.view.tag.key }}</span><span class="dtag__v">{{ row.view.tag.days }}<small>d</small></span>
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
                      </span>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
~~~~

with:

~~~~ts
                      </span>
                    </div>
                  </td>
                  @if (canEdit()) {
                    <td class="col-act">
                      @if (row.item.overdueDays !== null && !row.item.reminder?.acknowledgement) {
                        <button class="btn btn--sm" type="button" (click)="acknowledge.emit(target(row.item))">
                          <app-icon name="ack" size="xs" />Acknowledge<span class="sr-only"> {{ row.item.record.name }}’s review</span>
                        </button>
                      }
                    </td>
                  }
                </tr>
                @if (row.item.reminder?.acknowledgement; as acknowledgement) {
                  <tr class="ackrow">
                    <td class="ackrow__pad"></td>
                    <td [attr.colspan]="canEdit() ? 4 : 3"><app-acknowledged-note [acknowledgement]="acknowledgement" [reminder]="{ subject: 'review', dueOn: row.item.nextReviewDue }" /></td>
                  </tr>
                }
              }
            </tbody>
          </table>
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
    .gauge__txt { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .gauge__txt b { color: var(--c-ink); font-weight: 500; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    @media (max-width: 700px) { .col-days { width: 100%; } }
    @media (forced-colors: active) {
      .gauge__fill { forced-color-adjust: none; background: GrayText; }
      .gauge__over, .gauge__tick { forced-color-adjust: none; background: CanvasText; }
~~~~

with:

~~~~ts
    .gauge__txt { font: 400 var(--fs-mono-sm)/1.2 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .gauge__txt b { color: var(--c-ink); font-weight: 500; }
    .loading { padding: var(--s-5) var(--s-4); color: var(--c-steel); }
    .col-act { width: var(--col-act); text-align: right; white-space: nowrap; }
    tr.has-ack td { border-bottom: 0; }
    .ackrow td { padding-top: 0; }
    .ackrow td.ackrow__pad { padding: 0; }
    @media (max-width: 700px) {
      .col-days { width: 100%; }
      tr.has-ack { border-bottom: 0; padding-bottom: 0; }
      td.ackrow__pad { display: none; }
      td.col-act { width: 100%; text-align: left; padding-top: var(--s-2); }
    }
    @media (forced-colors: active) {
      .gauge__fill { forced-color-adjust: none; background: GrayText; }
      .gauge__over, .gauge__tick { forced-color-adjust: none; background: CanvasText; }
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
  /** "Review cycle by class: A 90 days · B 180 · C and D 365". */
  readonly cycles = input('');

  readonly thresholdChange = output<number>();
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();
~~~~

with:

~~~~ts
  /** "Review cycle by class: A 90 days · B 180 · C and D 365". */
  readonly cycles = input('');

  /** Editors acknowledge overdue reviews from their rows; everyone sees an acknowledged one's note. */
  readonly canEdit = input(false);

  readonly acknowledge = output<AcknowledgeTarget>();
  readonly thresholdChange = output<number>();
  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();
~~~~

In `client/src/app/dashboard/review-panel.ts`, replace:

~~~~ts
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: reviewView(item) })));
  protected readonly choices = computed(() => [...new Set([...THRESHOLDS, this.threshold()])].sort((a, b) => a - b));

  protected choose(event: Event): void {
    this.thresholdChange.emit(Number((event.target as HTMLSelectElement).value));
    this.fresh.set(true);
~~~~

with:

~~~~ts
  protected readonly rows = computed(() => (this.panel()?.items ?? []).map((item) => ({ item, view: reviewView(item) })));
  protected readonly choices = computed(() => [...new Set([...THRESHOLDS, this.threshold()])].sort((a, b) => a - b));

  protected target(item: DashboardReviewItem): AcknowledgeTarget {
    return {
      recordId: item.record.id,
      recordName: item.record.name,
      systemName: item.record.systemName,
      component: item.record.kind === 'component',
      subject: 'review',
      fieldKey: null,
      itemId: null,
      dueOn: item.nextReviewDue,
      reminderId: item.reminder?.id ?? null,
    };
  }

  protected choose(event: Event): void {
    this.thresholdChange.emit(Number((event.target as HTMLSelectElement).value));
    this.fresh.set(true);
~~~~

In `client/src/app/dashboard/dashboard-page.ts`, replace:

~~~~ts
import { AuthService } from '../auth/auth.service';
import { type DashboardPanelKey, PreferencesService } from '../preferences/preferences.service';
import { CreateDialog } from '../records/create-dialog';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { loadFailure } from '../shared/problems';
~~~~

with:

~~~~ts
import { AuthService } from '../auth/auth.service';
import { type DashboardPanelKey, PreferencesService } from '../preferences/preferences.service';
import { CreateDialog } from '../records/create-dialog';
import { AcknowledgeDialog } from '../reminders/acknowledge-dialog';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { loadFailure } from '../shared/problems';
~~~~

In `client/src/app/dashboard/dashboard-page.ts`, replace:

~~~~ts
 * page size remembered (`pageSizes.dashboard.*`); "Only mine" (remembered as `dashboard.mine`) narrows the first three
 * to the records the person owns or supports, by their account's email, and is turned off, with a note saying why, for
 * an account without one; the review threshold (`dashboard.reviewThresholdDays`) adds records not reviewed in that
 * many days. Each panel keeps showing its last page while the next one loads. Editors get New system and the ways to
 * fill gaps; Readers read.
 */
@Component({
  selector: 'app-dashboard-page',
  imports: [CreateDialog, ExpiringPanel, Icon, IncompletePanel, RecentPanel, ReviewPanel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard-page.html',
  styles: `
~~~~

with:

~~~~ts
 * page size remembered (`pageSizes.dashboard.*`); "Only mine" (remembered as `dashboard.mine`) narrows the first three
 * to the records the person owns or supports, by their account's email, and is turned off, with a note saying why, for
 * an account without one; the review threshold (`dashboard.reviewThresholdDays`) adds records not reviewed in that
 * many days. Each panel keeps showing its last page while the next one loads. Editors get New system, the ways to
 * fill gaps, and Acknowledge on expiring items and overdue reviews (sub-project 5b: the dashboard asks again once one is
 * acknowledged); Readers read.
 */
@Component({
  selector: 'app-dashboard-page',
  imports: [AcknowledgeDialog, CreateDialog, ExpiringPanel, Icon, IncompletePanel, RecentPanel, ReviewPanel],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard-page.html',
  styles: `
~~~~

In `client/src/app/dashboard/dashboard-page.html`, replace:

~~~~html
    </div>
  </div>
  <app-create-dialog #create kind="system" />

  @if (failure(); as failure) {
    <section class="notice notice--err" role="alert" aria-labelledby="dash-failed">
~~~~

with:

~~~~html
    </div>
  </div>
  <app-create-dialog #create kind="system" />
  <app-acknowledge-dialog #ack [you]="email()" (acknowledged)="dashboard.reload()" />

  @if (failure(); as failure) {
    <section class="notice notice--err" role="alert" aria-labelledby="dash-failed">
~~~~

In `client/src/app/dashboard/dashboard-page.html`, replace:

~~~~html
        [panel]="shown()?.expiring"
        [mine]="shown()?.mine ?? false"
        [busy]="busy()"
        (pageChange)="setPage('expiring', $event)"
        (pageSizeChange)="setSize('expiring', $event)"
      />
~~~~

with:

~~~~html
        [panel]="shown()?.expiring"
        [mine]="shown()?.mine ?? false"
        [busy]="busy()"
        [canEdit]="canEdit()"
        (acknowledge)="ack.open($event)"
        (pageChange)="setPage('expiring', $event)"
        (pageSizeChange)="setSize('expiring', $event)"
      />
~~~~

In `client/src/app/dashboard/dashboard-page.html`, replace:

~~~~html
        [busy]="busy()"
        [threshold]="threshold()"
        [cycles]="cycles()"
        (thresholdChange)="setThreshold($event)"
        (pageChange)="setPage('review', $event)"
        (pageSizeChange)="setSize('review', $event)"
~~~~

with:

~~~~html
        [busy]="busy()"
        [threshold]="threshold()"
        [cycles]="cycles()"
        [canEdit]="canEdit()"
        (acknowledge)="ack.open($event)"
        (thresholdChange)="setThreshold($event)"
        (pageChange)="setPage('review', $event)"
        (pageSizeChange)="setSize('review', $event)"
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  788 passed (788)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/dashboard/dashboard-page.html client/src/app/dashboard/dashboard-page.ts client/src/app/dashboard/expiring-panel.ts client/src/app/dashboard/review-panel.ts client/src/app/reminders/acknowledge-dialog.ts client/src/app/reminders/acknowledged-note.ts client/src/app/reminders/reminder-ladder.ts client/src/styles/tokens.css
git add client/src/app/dashboard/dashboard-page.spec.ts client/src/app/dashboard/testing.ts client/src/app/reminders/acknowledge-dialog.spec.ts
git commit -q -F - <<'EOF'
feat(client): Acknowledge on the dashboard: the window ladder, the Acknowledge dialog with its required note, and an acknowledged item's note under its row

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 12: A record's reminders, and the email's Acknowledge link

Decision 107 (spec 5 section 3: "Each record: a reminders history"; "opened by the email's link, after sign-in"; the approved sample `acknowledge.html`). The record page asks `GET records/{id}/reminders` with the record and shows a Reminders section (`RecordRemindersSection`, in the outline): who the emails go to and who never gets them, each reminder (`ReminderThread`) with its state, ladder and history, Acknowledge for Editors, and a system's components' open reminders. The plate gains a reminder tag, and each certificate and secret a Reminders line with "See its reminders". `?acknowledge={id}` (the email's link, which signs in first as any link does) opens the dialog for an Editor, and otherwise says why not (a Reader; acknowledged or closed meanwhile; not on this record); the parameter is then removed from the address.

**Files:**
- Create: `client/src/app/reminders/record-reminders.ts`, `client/src/app/reminders/reminder-thread.ts`
- Modify: `client/src/app/fields/record-context.ts`, `client/src/app/fields/types/certificate.ts`, `client/src/app/fields/types/secret.ts`, `client/src/app/records/record-page.html`, `client/src/app/records/record-page.ts`, `client/src/app/records/record-plate.ts`, `client/src/app/reminders/reminder-view.ts`
- Test: `client/src/app/records/record-page.spec.ts`, `client/src/app/reminders/reminder-view.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/reminders/reminder-view.spec.ts`, replace:

~~~~ts
import {
  acknowledgeWords,
  addDays,
  historyOf,
  kindIcon,
~~~~

with:

~~~~ts
import {
  acknowledgeWords,
  fieldReminderLine,
  addDays,
  historyOf,
  kindIcon,
~~~~

In `client/src/app/reminders/reminder-view.spec.ts`, replace:

~~~~ts
  when,
  windowAfterAcknowledging,
} from './reminder-view';
import { TODAY, acknowledgedEvent, delivered, harborReminders, harborTls, renewedSecret, sent } from './testing';

const WINDOWS = [90, 30, 7];

~~~~

with:

~~~~ts
  when,
  windowAfterAcknowledging,
} from './reminder-view';
import { CERT_ITEM, TODAY, acknowledgedEvent, delivered, harborReminders, harborTls, renewedSecret, sent } from './testing';

const WINDOWS = [90, 30, 7];

~~~~

In `client/src/app/reminders/reminder-view.spec.ts`, replace:

~~~~ts
      'Not confirmed for ana@riverton.example: the server sending it stopped before the relay answered, so it may have arrived.',
    ]);
    expect(historyOf(reminder, [], '07:00').at(-1)!.text).toBe('Nobody gets it: the record has no owner email or internal support contact with an address.');
  });
});

~~~~

with:

~~~~ts
      'Not confirmed for ana@riverton.example: the server sending it stopped before the relay answered, so it may have arrived.',
    ]);
    expect(historyOf(reminder, [], '07:00').at(-1)!.text).toBe('Nobody gets it: the record has no owner email or internal support contact with an address.');
    expect(historyOf(reminder, [], '07:00', false).at(-1)!.text).toBe('Reminders are off, so nothing goes until an Administrator turns them on.');
  });
});

~~~~

In `client/src/app/reminders/reminder-view.spec.ts`, replace:

~~~~ts
  it('shows the soonest open reminder, or an acknowledged one when every open one is', () => {
    expect(plateTag(harborReminders().items)).toEqual({ acknowledged: false, text: 'cert · 12 d' });
    expect(plateTag([harborTls({ state: 'acknowledged' })])).toEqual({ acknowledged: true, text: 'cert · 12 d' });
    expect(plateTag([renewedSecret(), harborTls({ id: null })])).toBeNull();
  });
});
~~~~

with:

~~~~ts
  it('shows the soonest open reminder, or an acknowledged one when every open one is', () => {
    expect(plateTag(harborReminders().items)).toEqual({ acknowledged: false, text: 'cert · 12 d' });
    expect(plateTag([harborTls({ state: 'acknowledged' })])).toEqual({ acknowledged: true, text: 'cert · 12 d' });
    expect(plateTag([renewedSecret(), harborTls({ id: null })])).toEqual({ acknowledged: false, text: 'cert · 12 d' });
    expect(plateTag([renewedSecret()])).toBeNull();
  });
});

describe('a certificate’s or secret’s reminders line', () => {
  it('says what went last and when the next goes, who acknowledged it, or that a renewal closed it', () => {
    const acknowledged = harborTls({ state: 'acknowledged', events: [acknowledgedEvent('2026-10-03T19:32:00Z', 'Marcus Lee', 'Renewal requested.', '2026-10-08', 30)] });
    const at = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date('2026-10-03T19:32:00Z'));

    expect(fieldReminderLine([harborTls()], CERT_ITEM, TODAY)).toBe('30-day reminder sent Sep 15 · the 7-day reminder goes Oct 8');
    expect(fieldReminderLine([acknowledged], CERT_ITEM, TODAY)).toBe(`Acknowledged by Marcus Lee, Oct 3 at ${at} · the 7-day reminder goes Oct 8`);
    expect(fieldReminderLine([harborTls({ id: null, events: [], next: { window: 30, on: TODAY } })], CERT_ITEM, TODAY)).toBe('The 30-day reminder goes today');
    expect(fieldReminderLine([renewedSecret()], renewedSecret().itemId, TODAY)).toBe('Renewed Sep 22, which closed its reminder.');
    expect(fieldReminderLine([harborTls()], 'another', TODAY)).toBeNull();
  });
});
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Editor } from '@tiptap/core';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Handover } from '../shared/handover';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
~~~~

with:

~~~~ts
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { Editor } from '@tiptap/core';
import type { Attachment, KnowledgeEntry, MeResponse, RecordLink, RecordReminders, RecordResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { TLS_REMINDER, acknowledgedEvent, harborReminders, harborTls } from '../reminders/testing';
import { Handover } from '../shared/handover';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
  });

  /** Opens a system's page and answers its four requests. */
  async function open(url: string, system: RecordResponse = harbor(), entries: KnowledgeEntry[] = HARBOR_ENTRIES, links: RecordLink[] = HARBOR_LINKS, files: Attachment[] = [diagram]): Promise<HTMLElement> {
    void harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(entries);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush(links);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush(files);
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }
~~~~

with:

~~~~ts
  });

  /** Opens a system's page and answers its four requests. */
  async function open(
    url: string,
    system: RecordResponse = harbor(),
    entries: KnowledgeEntry[] = HARBOR_ENTRIES,
    links: RecordLink[] = HARBOR_LINKS,
    files: Attachment[] = [diagram],
    reminders: RecordReminders = harborReminders(),
  ): Promise<HTMLElement> {
    void harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(entries);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush(links);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush(files);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(reminders);
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    expect(words(page.querySelector('.plate__grid .cell'))).toBe('ServiceNow CI CI0004127 Harbor HR Production');
    expect(words(page.querySelectorAll('.plate__grid .cell')[4]!)).toBe('Last reviewed Aug 23, 2026 41 days ago by Dana Whitfield');
    expect(words(page.querySelectorAll('.plate__grid .cell')[5]!)).toBe('Next review due Nov 21, 2026 In 49 days · class A, every 90 days');
    expect(words(page.querySelector('.plate__foot'))).toBe('Last changed 3 days ago by Marcus Lee In cycle 49 days to review');
  });

  it('shows every section with something in it, numbered, with empty fields offered and record-only fields marked', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual([
      'Overview', 'Environments', 'Support contacts', 'Vendor', 'Certificates and secrets', 'Operations', 'Components', 'Links', 'Attachments', 'Common problems and solutions',
    ]);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07', '08', '09', '10']);
    expect(page.querySelector('#sec-overview .prose .rte')?.innerHTML).toBe('<p>Northwind hosts the application.</p>');
    expect(page.querySelector('#sec-overview')?.textContent).not.toContain('CI0004127');
    expect(page.querySelector('#sec-operations .field--local .local')?.textContent).toBe('This record only');
~~~~

with:

~~~~ts
    expect(words(page.querySelector('.plate__grid .cell'))).toBe('ServiceNow CI CI0004127 Harbor HR Production');
    expect(words(page.querySelectorAll('.plate__grid .cell')[4]!)).toBe('Last reviewed Aug 23, 2026 41 days ago by Dana Whitfield');
    expect(words(page.querySelectorAll('.plate__grid .cell')[5]!)).toBe('Next review due Nov 21, 2026 In 49 days · class A, every 90 days');
    expect(words(page.querySelector('.plate__foot'))).toBe('Last changed 3 days ago by Marcus Lee Reminder open cert · 12 d In cycle 49 days to review');
    expect(page.querySelector('.plate__foot a.stag')?.getAttribute('href')).toContain('#sec-panel-reminders');
  });

  it('shows every section with something in it, numbered, with empty fields offered and record-only fields marked', async () => {
    const page = await open(`/systems/${HARBOR_ID}`);

    expect([...page.querySelectorAll('.rsec__title')].map((h) => h.textContent?.trim())).toEqual([
      'Overview', 'Environments', 'Support contacts', 'Vendor', 'Certificates and secrets', 'Operations', 'Components', 'Links', 'Attachments', 'Common problems and solutions', 'Reminders',
    ]);
    expect([...page.querySelectorAll('.rsec__no')].map((n) => n.textContent)).toEqual(['01', '02', '03', '04', '05', '06', '07', '08', '09', '10', '11']);
    expect(page.querySelector('#sec-overview .prose .rte')?.innerHTML).toBe('<p>Northwind hosts the application.</p>');
    expect(page.querySelector('#sec-overview')?.textContent).not.toContain('CI0004127');
    expect(page.querySelector('#sec-operations .field--local .local')?.textContent).toBe('This record only');
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    const page = await open(`/systems/${HARBOR_ID}`);
    const links = [...page.querySelectorAll<HTMLAnchorElement>('.secnav a')];

    expect(links.map((a) => words(a))).toEqual(['Overview', 'Environments 2', 'Support contacts 2', 'Vendor', 'Certificates and secrets 1', 'Operations', 'Components 1', 'Links 2', 'Attachments 1', 'Problems 4']);
    expect(links[3]!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}#sec-vendor`);
  });

~~~~

with:

~~~~ts
    const page = await open(`/systems/${HARBOR_ID}`);
    const links = [...page.querySelectorAll<HTMLAnchorElement>('.secnav a')];

    expect(links.map((a) => words(a))).toEqual(['Overview', 'Environments 2', 'Support contacts 2', 'Vendor', 'Certificates and secrets 1', 'Operations', 'Components 1', 'Links 2', 'Attachments 1', 'Problems 4', 'Reminders 1']);
    expect(links[3]!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}#sec-vendor`);
  });

~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush([]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    TestBed.tick();
    expect(harness.routeNativeElement?.querySelector('#sec-panel-knowledge')).toBeNull();
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(HARBOR_ENTRIES);
~~~~

with:

~~~~ts
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor()), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/links?includeComponents=true`).flush([]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/attachments`).flush([]);
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders({ items: [] }));
    TestBed.tick();
    expect(harness.routeNativeElement?.querySelector('#sec-panel-knowledge')).toBeNull();
    http.expectOne(`/api/v1/records/${HARBOR_ID}/knowledge-entries?includeComponents=true`).flush(HARBOR_ENTRIES);
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    http.expectOne(`/api/v1/records/${FEED_ID}/knowledge-entries?includeComponents=true`).flush([HARBOR_ENTRIES[0]]);
    http.expectOne(`/api/v1/records/${FEED_ID}/links`).flush([]);
    http.expectOne(`/api/v1/records/${FEED_ID}/attachments`).flush([]);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor({ components: [...harbor().components, { ...harbor().components[0]!, id: 'sync', name: 'Nightly roster sync' }] })), { interval: 1 });
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
~~~~

with:

~~~~ts
    http.expectOne(`/api/v1/records/${FEED_ID}/knowledge-entries?includeComponents=true`).flush([HARBOR_ENTRIES[0]]);
    http.expectOne(`/api/v1/records/${FEED_ID}/links`).flush([]);
    http.expectOne(`/api/v1/records/${FEED_ID}/attachments`).flush([]);
    http.expectOne(`/api/v1/records/${FEED_ID}/reminders`).flush(harborReminders({ items: [], components: [] }));
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(harbor({ components: [...harbor().components, { ...harbor().components[0]!, id: 'sync', name: 'Nightly roster sync' }] })), { interval: 1 });
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
~~~~

In `client/src/app/records/record-page.spec.ts`, replace:

~~~~ts
    expect(page.querySelector('#sec-restore .prose .rte')?.innerHTML).toBe('<ol><li>Tell Payroll.</li><li>Restore.</li></ol>');
  });
});
~~~~

with:

~~~~ts
    expect(page.querySelector('#sec-restore .prose .rte')?.innerHTML).toBe('<ol><li>Tell Payroll.</li><li>Restore.</li></ol>');
  });
});

describe('RecordPage: reminders', () => {
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const show = vi.fn();
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    supportDialogs();
    show.mockClear();
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
    TestBed.configureTestingModule({ providers: [...recordPageProviders, { provide: AuthService, useValue: { user } }, { provide: ToastService, useValue: { show } }] });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function open(url = `/systems/${HARBOR_ID}`, reminders: RecordReminders = harborReminders(), system: RecordResponse = harbor()): Promise<HTMLElement> {
    void harness.navigateByUrl(url);
    await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`).flush(system), { interval: 1 });
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(reminders);
    http.match((r) => r.url.startsWith(`/api/v1/records/${HARBOR_ID}/`)).forEach((r) => r.flush([]));
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('lists its reminders last: who gets them, each with its ladder and history, and its components’', async () => {
    const page = await open();
    const section = page.querySelector<HTMLElement>('#sec-panel-reminders')!;

    expect(words(section.querySelector('.rsec__head'))).toBe('11 Reminders 1 open 1 closed');
    expect(words(section.querySelector('.rsec__intro'))).toBe(
      'Emailed each morning at 07:00 to the owner and the internal support contacts with an email: Dana Whitfield, HRIS Team, Priya Raman and Marcus Lee. Northwind Support Desk is an external contact and never gets them.',
    );
    const threads = [...section.querySelectorAll('app-reminder-thread')];
    expect(threads.map((t) => words(t.querySelector('.rthread__title')))).toEqual([
      'Certificate harbor.riverton.example (TLS) Open 30-day window',
      'Secret Northwind API client secret Closed renewed Sep 22',
    ]);
    expect(words(threads[0]!.querySelector('.rthread__sub'))).toBe('Expires Oct 15, 2026, in 12 days');
    expect(threads[0]!.querySelectorAll('.ladder__stop')).toHaveLength(4);
    expect([...threads[0]!.querySelectorAll('.rlog .ev')].map((e) => words(e))).toEqual(['Sent · 90 days', 'Sent · 30 days', 'Sent again', 'Next · 7 days']);
    expect(words(threads[1]!.querySelector('.rthread__sub'))).toBe('It was due to expire Oct 31, 2026. It now expires Feb 14, 2027.');
    expect(threads[1]!.querySelector('.ladder')).toBeNull();
    expect(words(section.querySelector('.rsec__intro--foot'))).toBe('Components keep their own reminders. Payroll export feed has 1 open.');
  });

  it('acknowledges from its section, and reads its reminders again', async () => {
    const page = await open();
    page.querySelector<HTMLButtonElement>('#sec-panel-reminders .rthread__act button')!.click();
    http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders());
    await harness.fixture.whenStable();
    const dialog = page.querySelector('app-acknowledge-dialog dialog')!;
    expect(dialog.hasAttribute('open')).toBe(true);

    const note = dialog.querySelector<HTMLTextAreaElement>('#ack-note')!;
    note.value = 'Renewal requested.';
    note.dispatchEvent(new Event('input'));
    dialog.querySelector('form')!.dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'POST', url: '/api/v1/reminders/acknowledge' }).flush(harborTls({ state: 'acknowledged' }));
    await vi.waitFor(() => http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders({ items: [harborTls({ state: 'acknowledged' })] })));
    await harness.fixture.whenStable();

    expect(words(page.querySelector('.plate__foot a.stag'))).toBe('Reminder acknowledged cert · 12 d');
    expect(page.querySelector('.plate__foot a.stag')!.getAttribute('aria-label')).toBe('Reminder acknowledged, cert · 12 d');
  });

  it('opens Acknowledge from an email’s link for an Editor, and drops the link from the address', async () => {
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`);
    await vi.waitFor(() => http.expectOne(`/api/v1/records/${HARBOR_ID}/reminders`).flush(harborReminders()));
    await harness.fixture.whenStable();

    expect(words(page.querySelector('.notice'))).toBe(
      'From email Opened from a reminder email The dialog is open for the certificate the email named. Close it to read Harbor HR first; Acknowledge stays in the Reminders section below.',
    );
    expect(page.querySelector('app-acknowledge-dialog dialog')?.hasAttribute('open')).toBe(true);
    expect(TestBed.inject(Router).url).toBe(`/systems/${HARBOR_ID}`);
  });

  it('says who already acknowledged a reminder an email’s link names', async () => {
    const acknowledged = harborTls({ state: 'acknowledged', events: [acknowledgedEvent('2026-09-30T14:12:00Z', 'Dana Whitfield', 'PKI request RITM0041877 is in.', '2026-10-08', 30)] });
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`, harborReminders({ items: [acknowledged] }));

    const at = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date('2026-09-30T14:12:00Z'));
    expect(words(page.querySelector('.notice'))).toBe(
      `Done Dana Whitfield already acknowledged this on Sep 30 at ${at} “PKI request RITM0041877 is in.” It stays quiet until the 7-day reminder on Oct 8. Nothing more to do unless the plan changes. See its reminders`,
    );
    expect(page.querySelector('app-acknowledge-dialog dialog')?.hasAttribute('open')).toBe(false);
  });

  it('says an archived record’s reminders close at the next run, rather than opening the dialog', async () => {
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`, harborReminders(), harbor({ isArchived: true }));

    expect(words(page.querySelector('.notice .notice__txt'))).toBe('Harbor HR is archived Its reminders close at the next run. Restore it to acknowledge them.');
    expect(page.querySelector('app-acknowledge-dialog dialog')?.hasAttribute('open')).toBe(false);
  });

  it('tells a Reader that only Editors acknowledge', async () => {
    user.set({ id: 'u-2', userName: 'pr', displayName: 'Priya Raman', roles: ['Reader'] });
    const page = await open(`/systems/${HARBOR_ID}?acknowledge=${TLS_REMINDER}`);

    expect(words(page.querySelector('.notice .notice__txt'))).toBe(
      'Only Editors can acknowledge reminders You can read Harbor HR and its reminders. To record what was done, ask Dana Whitfield, the owner, or an Editor to acknowledge it.',
    );
    expect(page.querySelector('#sec-panel-reminders .rthread__act')).toBeNull();
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] No matching export in "src/app/reminders/reminder-view.ts" for import "fieldReminderLine"
✘ [ERROR] TS2305: Module '"./reminder-view"' has no exported member 'fieldReminderLine'. 
✘ [ERROR] TS2554: Expected 3 arguments, but got 4. 
~~~~

- [ ] **Step 3: The section, the plate's tag, the fields' lines and the link**

In `client/src/app/reminders/reminder-view.ts`, replace:

~~~~ts
  }
}

/** A reminder's history, oldest first, and (while it is open) when its next reminder goes. */
export function historyOf(reminder: Reminder, recipients: readonly ReminderPerson[], runAt: string): HistoryRow[] {
  const rows: { at: string; row: HistoryRow }[] = [];
  const expired = reminder.days < 0;
  for (const event of reminder.events) {
~~~~

with:

~~~~ts
  }
}

/** A reminder's history, oldest first, and (while it is open) when its next reminder goes, or that reminders are off. */
export function historyOf(reminder: Reminder, recipients: readonly ReminderPerson[], runAt: string, enabled = true): HistoryRow[] {
  const rows: { at: string; row: HistoryRow }[] = [];
  const expired = reminder.days < 0;
  for (const event of reminder.events) {
~~~~

In `client/src/app/reminders/reminder-view.ts`, replace:

~~~~ts
      tone: 'next',
      to: [],
      who: null,
      text: n === 0 ? 'Nobody gets it: the record has no owner email or internal support contact with an address.' : `Goes to ${n === 1 ? 'the 1 address' : `the same ${n} addresses`}, unless ${what} first.`,
      note: null,
      errors: [],
    });
~~~~

with:

~~~~ts
      tone: 'next',
      to: [],
      who: null,
      text: !enabled
        ? 'Reminders are off, so nothing goes until an Administrator turns them on.'
        : n === 0
          ? 'Nobody gets it: the record has no owner email or internal support contact with an address.'
          : `Goes to ${n === 1 ? 'the 1 address' : `the same ${n} addresses`}, unless ${what} first.`,
      note: null,
      errors: [],
    });
~~~~

In `client/src/app/reminders/reminder-view.ts`, replace:

~~~~ts

/** The record plate's reminder tag: the soonest open reminder, or the soonest acknowledged one when every open one is. */
export function plateTag(items: readonly Reminder[]): { readonly acknowledged: boolean; readonly text: string } | null {
  const live = items.filter((i) => i.id && i.state !== 'closed').sort((a, b) => a.dueOn.localeCompare(b.dueOn));
  const open = live.find((i) => i.state === 'open');
  const shown = open ?? live[0];
  if (!shown) {
~~~~

with:

~~~~ts

/** The record plate's reminder tag: the soonest open reminder, or the soonest acknowledged one when every open one is. */
export function plateTag(items: readonly Reminder[]): { readonly acknowledged: boolean; readonly text: string } | null {
  const live = items.filter((i) => i.state !== 'closed').sort((a, b) => a.dueOn.localeCompare(b.dueOn));
  const open = live.find((i) => i.state === 'open');
  const shown = open ?? live[0];
  if (!shown) {
~~~~

In `client/src/app/reminders/reminder-view.ts`, replace:

~~~~ts
  const days = shown.subject === 'review' ? `${shown.days} d over` : `${shown.days} d`;
  return { acknowledged: !open, text: `${shortKind(shown)} · ${days}` };
}
~~~~

with:

~~~~ts
  const days = shown.subject === 'review' ? `${shown.days} d over` : `${shown.days} d`;
  return { acknowledged: !open, text: `${shortKind(shown)} · ${days}` };
}

/**
 * What a certificate or secret on the record page says of its reminder (the samples' "Reminders" line): the last one
 * sent, or who acknowledged it, and when the next goes; or that a renewal closed it. Null when it has none.
 */
export function fieldReminderLine(items: readonly Reminder[], itemId: string | null, today: string): string | null {
  const mine = itemId ? items.filter((i) => i.itemId === itemId) : [];
  const live = mine.find((i) => i.state !== 'closed');
  if (live) {
    const sentEvent = live.events.filter((e) => e.kind === 'sent').at(-1);
    const acknowledged = live.state === 'acknowledged' ? live.events.filter((e) => e.kind === 'acknowledged').at(-1) : undefined;
    const first = acknowledged
      ? `Acknowledged by ${acknowledged.by}, ${formatShortDay(acknowledged.at.slice(0, 10))} at ${new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(acknowledged.at))}`
      : sentEvent
        ? `${sentEvent.window ? `${sentEvent.window}-day reminder` : 'Reminder on the day'} sent ${formatShortDay(sentEvent.at.slice(0, 10))}`
        : null;
    const next = live.next
      ? `${live.next.window ? `the ${live.next.window}-day reminder` : 'the reminder on the day'} goes ${live.next.on === today ? 'today' : formatShortDay(live.next.on)}`
      : 'its last reminder has gone';
    const line = [first, next].filter((part): part is string => part !== null).join(' · ');
    return line.charAt(0).toUpperCase() + line.slice(1);
  }

  const renewed = mine.filter((i) => i.closed?.reason === 'renewed').sort((a, b) => b.closed!.at.localeCompare(a.closed!.at))[0];
  return renewed ? `Renewed ${formatShortDay(renewed.closed!.at.slice(0, 10))}, which closed its reminder.` : null;
}
~~~~

Create `client/src/app/reminders/reminder-thread.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Reminder, ReminderPerson } from '../api/types';
import { formatDay, formatShortDay } from '../shared/dates';
import { Icon } from '../shared/icon';
import { dayCount, historyOf, kindIcon, kindLabel, ladderOf, quietUntil } from './reminder-view';
import { ReminderLadder } from './reminder-ladder';

/**
 * One reminder on a record (the approved sample's Reminders section): what it is about and where it stands (open in its
 * window, acknowledged and quiet until when, or closed and why), its ladder while it is open, and its history: what went
 * to whom (an address that didn't get it in red, with why), who acknowledged it and their note, and when the next goes.
 */
@Component({
  selector: 'app-reminder-thread',
  imports: [Icon, ReminderLadder],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="rthread" [class.is-closed]="reminder().state === 'closed'" [attr.aria-labelledby]="titleId()">
      <div class="rthread__head">
        <span class="cs__icon" aria-hidden="true"><app-icon [name]="icon()" size="md" /></span>
        <div class="rthread__title">
          <span class="kind">{{ kind() }}</span>
          <span [id]="titleId()" [class.cs-name]="mono()">{{ title() }}</span>
          <span class="stag" [class.stag--warn]="reminder().state === 'open'" [class.stag--ack]="reminder().state === 'acknowledged'" [class.stag--go]="reminder().state === 'closed'">
            <span>{{ stateLabel() }}</span><span>{{ stateDetail() }}</span>
          </span>
        </div>
        @if (canAcknowledge()) {
          <div class="rthread__act">
            <button class="btn btn--sm" type="button" (click)="acknowledge.emit(reminder())"><app-icon name="ack" size="xs" />Acknowledge<span class="sr-only"> {{ reminder().name }}</span></button>
          </div>
        }
        <p class="rthread__sub">{{ sub() }}</p>
      </div>
      @if (ladder(); as ladder) {
        <div class="rthread__ladder"><app-reminder-ladder [ladder]="ladder" [small]="true" /></div>
      }
      @if (rows().length > 0) {
        <ol class="rlog" [attr.aria-label]="'Reminders for ' + reminder().name">
          @for (row of rows(); track $index) {
            <li [class.is-next]="row.tone === 'next'">
              <span class="rlog__when">{{ row.when }}</span>
              <span class="ev" [class]="row.tone ? 'ev ev--' + row.tone : 'ev'">{{ row.event }}</span>
              <div class="rlog__body">
                @if (row.to.length > 0) {
                  <span class="rlog__to">
                    @for (chip of row.to; track chip.email) {
                      <span class="addr-chip" [class.is-fail]="chip.failed">{{ chip.email }}@if (chip.failed) {<span class="sr-only"> (not delivered)</span>}</span>
                    }
                  </span>
                }
                @if (row.who) {
                  <b>{{ row.who }}</b>
                }
                {{ row.text }}
                @if (row.note) {
                  <p class="rlog__note">{{ row.note }}</p>
                }
                @for (error of row.errors; track $index) {
                  <p class="rlog__err">{{ error }}</p>
                }
              </div>
            </li>
          }
        </ol>
      }
    </article>
  `,
  styles: `
    .rthread { border-bottom: var(--line) solid var(--c-hairline); }
    .rthread:last-child { border-bottom: 0; }
    .rthread.is-closed { background: var(--c-panel); }
    .rthread.is-closed .rthread__title > :not(.stag) { color: var(--c-steel); }
    .rthread__head { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; gap: var(--s-1) var(--s-3); align-items: center; padding: var(--s-4) var(--s-5) var(--s-2); }
    .rthread__title { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; min-width: 0; }
    .rthread__sub { grid-column: 2; font-size: var(--fs-sm); color: var(--c-steel); }
    .rthread__act { grid-row: 1 / span 2; grid-column: 3; display: flex; gap: var(--s-2); }
    .rthread__ladder { padding: 0 var(--s-5) var(--s-3); max-width: var(--ladder-max); }
    .cs-name { font: 500 var(--fs-mono)/1.4 var(--f-mono); overflow-wrap: anywhere; }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .rlog { margin: 0 var(--s-5) var(--s-4); padding: 0; list-style: none; border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); background: var(--c-raised); }
    .rlog > li { display: grid; grid-template-columns: var(--rlog-when) var(--rlog-what) minmax(0, 1fr); gap: var(--s-1) var(--s-3); align-items: baseline; padding: var(--s-2) var(--s-3); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    .rlog > li:last-child { border-bottom: 0; }
    .rlog > li.is-next { background: var(--c-panel); }
    .rlog__when { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-steel); white-space: nowrap; }
    .rlog__body { min-width: 0; }
    .rlog__to { display: flex; flex-wrap: wrap; gap: var(--s-1); }
    .addr-chip { padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono-sm)/1.6 var(--f-mono); overflow-wrap: anywhere; }
    .addr-chip.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .rlog__err { color: var(--c-red); font-weight: 600; margin-top: var(--s-1); }
    .rlog__note { margin-top: var(--s-1); max-width: var(--prose-w); white-space: pre-line; }
    .rlog__note::before { content: '“'; color: var(--c-steel); }
    .rlog__note::after { content: '”'; color: var(--c-steel); }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--retry::before { background: transparent; border-style: dashed; }
    .ev--ack::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .ev--closed { color: var(--c-go); }
    .ev--closed::before { background: var(--c-go); border-color: var(--c-go); }
    .ev--next { color: var(--c-steel); }
    .ev--next::before { background: transparent; border-style: dashed; border-color: var(--c-steel); }
    @media (max-width: 700px) {
      .rthread__head { grid-template-columns: auto minmax(0, 1fr); padding: var(--s-4) var(--s-4) var(--s-2); }
      .rthread__act { grid-row: auto; grid-column: 1 / -1; }
      .rthread__sub { grid-column: 1 / -1; }
      .rthread__ladder { padding: 0 var(--s-4) var(--s-3); }
      .rlog { margin: 0 var(--s-4) var(--s-4); }
      .rlog > li { grid-template-columns: minmax(0, 1fr) auto; }
      .rlog__body { grid-column: 1 / -1; }
    }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; } }
  `,
})
export class ReminderThread {
  readonly reminder = input.required<Reminder>();
  readonly windows = input.required<readonly number[]>();
  readonly today = input.required<string>();
  readonly recipients = input.required<readonly ReminderPerson[]>();
  readonly runAt = input.required<string>();
  readonly enabled = input(true);
  readonly canAcknowledge = input(false);

  readonly acknowledge = output<Reminder>();

  protected readonly titleId = computed(() => `rt-${this.reminder().id ?? `${this.reminder().fieldKey}-${this.reminder().itemId ?? 'review'}`}`);
  protected readonly icon = computed(() => kindIcon(this.reminder()));
  protected readonly kind = computed(() => kindLabel(this.reminder()));
  protected readonly mono = computed(() => this.reminder().kind === 'certificate' || this.reminder().kind === 'secret');
  protected readonly title = computed(() => (this.reminder().subject === 'review' ? 'Review overdue' : this.reminder().name));

  protected readonly stateLabel = computed(() => ({ open: 'Open', acknowledged: 'Acknowledged', closed: 'Closed' })[this.reminder().state]);
  protected readonly stateDetail = computed(() => {
    const r = this.reminder();
    if (r.state === 'closed') {
      const reason = r.closed?.reason ?? 'removed';
      const when = r.closed ? formatShortDay(r.closed.at.slice(0, 10)) : '';
      return `${reason === 'rescheduled' ? 'review date moved' : reason} ${when}`.trim();
    }

    if (r.state === 'acknowledged') {
      const last = r.events.filter((e) => e.kind === 'acknowledged').at(-1);
      return last ? quietUntil(last, r).replace('Quiet until', 'quiet until') : 'quiet';
    }

    if (r.subject === 'review') {
      return `${dayCount(r.days)} overdue`;
    }

    return r.window === null ? 'not in a window yet' : r.window === 0 ? (r.days < 0 ? 'expired' : 'on the day') : `${r.window}-day window`;
  });

  protected readonly sub = computed(() => {
    const r = this.reminder();
    if (r.subject === 'review') {
      return `It was due for review on ${formatDay(r.dueOn)}${r.state === 'closed' ? '.' : `, ${dayCount(r.days)} ago.`}`;
    }

    if (r.state === 'closed' && r.closed?.reason === 'renewed' && r.closed.changedTo) {
      return `It was due to expire ${formatDay(r.dueOn)}. It now expires ${formatDay(r.closed.changedTo)}.`;
    }

    return r.days < 0 ? `Expired ${formatDay(r.dueOn)}, ${dayCount(-r.days)} ago` : r.days === 0 ? `Expires today, ${formatDay(r.dueOn)}` : `Expires ${formatDay(r.dueOn)}, in ${dayCount(r.days)}`;
  });

  protected readonly ladder = computed(() => (this.reminder().state === 'closed' ? null : ladderOf(this.reminder(), this.windows(), this.today())));
  protected readonly rows = computed(() => historyOf(this.reminder(), this.recipients(), this.runAt(), this.enabled()));
}
~~~~

Create `client/src/app/reminders/record-reminders.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { RecordReminders, Reminder } from '../api/types';
import { Icon } from '../shared/icon';
import { sentenceList } from './reminder-view';
import { ReminderThread } from './reminder-thread';

/**
 * A record's Reminders section (sub-project 5 spec 3 "5b"; the approved sample acknowledge.html): who the emails go to
 * (and the external contacts who never get them), each reminder with its ladder and history, those still coming first,
 * and for a system, its components' open reminders (components keep their own). Editors acknowledge from here.
 */
@Component({
  selector: 'app-record-reminders',
  imports: [Icon, ReminderThread, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="rsec" id="sec-panel-reminders" aria-labelledby="h-panel-reminders">
      <div class="rsec__head">
        <span class="rsec__no">{{ number() }}</span>
        <h2 class="rsec__title" id="h-panel-reminders" tabindex="-1">Reminders</h2>
        <span class="rsec__end">
          @if (counts().open > 0) {
            <span class="stag stag--warn"><span>{{ counts().open }} open</span></span>
          }
          @if (counts().acknowledged > 0) {
            <span class="stag stag--ack"><span>{{ counts().acknowledged }} acknowledged</span></span>
          }
          @if (counts().closed > 0) {
            <span>{{ counts().closed }} closed</span>
          }
        </span>
      </div>
      <div class="rsec__body rsec__body--flush">
        <p class="rsec__intro"><app-icon name="mail" size="xs" /><span>{{ intro() }}</span></p>
        @for (item of reminders().items; track item.id ?? item.subject + item.fieldKey + item.itemId + item.dueOn) {
          <app-reminder-thread
            [reminder]="item"
            [windows]="reminders().windows"
            [today]="reminders().today"
            [recipients]="reminders().recipients"
            [runAt]="reminders().runAt"
            [enabled]="reminders().enabled"
            [canAcknowledge]="canEdit() && item.state === 'open'"
            (acknowledge)="acknowledge.emit($event)"
          />
        } @empty {
          <p class="rsec__group muted">Nothing to remind anyone about: no certificate, secret or watched date of {{ name() }} is within its reminder windows, and its review isn’t overdue.</p>
        }
        @if (reminders().components.length > 0) {
          <p class="rsec__intro rsec__intro--foot">
            <app-icon name="layers" size="xs" />
            <span>
              Components keep their own reminders.
              @for (c of reminders().components; track c.id; let last = $last) {
                <a [routerLink]="['/components', c.id]" fragment="sec-panel-reminders">{{ c.name }}</a> has {{ c.open === 0 ? 'none open' : c.open + ' open' }}{{ last ? '.' : ';' }}
              }
            </span>
          </p>
        }
      </div>
    </section>
  `,
  styles: `
    .rsec__intro { display: flex; gap: var(--s-2); align-items: flex-start; padding: var(--s-3) var(--s-5); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel); }
    .rsec__intro--foot { border-top: var(--line) solid var(--c-hairline); border-bottom: 0; }
    .rsec__intro app-icon { display: contents; }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    @media (max-width: 700px) { .rsec__intro { padding: var(--s-3) var(--s-4); } }
  `,
})
export class RecordRemindersSection {
  readonly reminders = input.required<RecordReminders>();
  readonly number = input.required<string>();
  readonly name = input.required<string>();
  readonly canEdit = input(false);

  readonly acknowledge = output<Reminder>();

  protected readonly counts = computed(() => {
    const items = this.reminders().items;
    return {
      open: items.filter((i) => i.state === 'open').length,
      acknowledged: items.filter((i) => i.state === 'acknowledged').length,
      closed: items.filter((i) => i.state === 'closed').length,
    };
  });

  /** Who the emails go to, and who never gets them. */
  protected readonly intro = computed(() => {
    const r = this.reminders();
    const people = sentenceList(r.recipients.map((p) => p.name ?? p.email ?? ''));
    const never = r.neverEmailed.map((p) => p.name ?? p.email ?? '');
    const external = never.length === 0 ? '' : ` ${sentenceList(never)} ${never.length === 1 ? 'is an external contact and never gets' : 'are external contacts and never get'} them.`;
    if (r.recipients.length === 0) {
      return `Nobody gets these reminders: ${this.name()} has no owner email and no internal support contact with an email.${external}`;
    }

    const who = `the owner and the internal support contacts with an email: ${people}.`;
    return r.enabled
      ? `Emailed each morning at ${r.runAt} to ${who}${external}`
      : `Reminders are off, so nothing is emailed. Once an Administrator turns them on, they go each morning at ${r.runAt} to ${who}${external}`;
  });
}
~~~~

In `client/src/app/fields/record-context.ts`, replace:

~~~~ts
import type { Signal } from '@angular/core';
import type { Attachment } from '../api/types';

/**
 * What the field displays on one record page share, provided by that page: the record's id (secret values are
~~~~

with:

~~~~ts
import type { Signal } from '@angular/core';
import type { Attachment, Reminder } from '../api/types';

/**
 * What the field displays on one record page share, provided by that page: the record's id (secret values are
~~~~

In `client/src/app/fields/record-context.ts`, replace:

~~~~ts
export abstract class RecordContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;
}
~~~~

with:

~~~~ts
export abstract class RecordContext {
  abstract readonly recordId: Signal<string>;
  abstract readonly attachments: Signal<readonly Attachment[]>;

  /** The record's reminders (sub-project 5b), when the page has read them: a certificate or secret says where its reminder stands. */
  readonly reminders?: Signal<readonly Reminder[]>;
}
~~~~

In `client/src/app/fields/types/certificate.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, formatDay } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { asArray, member, uniqueId } from '../values';

/** "Oct 15, 2026 (12 days)", "Oct 3, 2026 (today)", "Sep 30, 2026 (expired)". A malformed date is shown as it is. */
~~~~

with:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, daysFrom, formatDay, isoDay } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { fieldReminderLine } from '../../reminders/reminder-view';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { RecordContext } from '../record-context';
import { asArray, member, uniqueId } from '../values';

/** "Oct 15, 2026 (12 days)", "Oct 3, 2026 (today)", "Sep 30, 2026 (expired)". A malformed date is shown as it is. */
~~~~

In `client/src/app/fields/types/certificate.ts`, replace:

~~~~ts
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly renewalNotes: string | null;
}

/** Certificates as plates: subject, issuer, thumbprint, where installed, expiry with its days tag, renewal notes. */
@Component({
  selector: 'app-certificate-display',
  imports: [ExpiryTag, Icon],
~~~~

with:

~~~~ts
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly renewalNotes: string | null;
  readonly reminder: string | null;
}

/**
 * Certificates as plates: subject, issuer, thumbprint, where installed, expiry with its days tag, renewal notes, and on a
 * record page where its reminder stands (sub-project 5b).
 */
@Component({
  selector: 'app-certificate-display',
  imports: [ExpiryTag, Icon],
~~~~

In `client/src/app/fields/types/certificate.ts`, replace:

~~~~ts
            @if (cert.renewalNotes) {
              <div class="span-3"><dt class="label">Renewal</dt><dd class="pre-line">{{ cert.renewalNotes }}</dd></div>
            }
          </dl>
        </div>
        @if (cert.expiresOn) {
~~~~

with:

~~~~ts
            @if (cert.renewalNotes) {
              <div class="span-3"><dt class="label">Renewal</dt><dd class="pre-line">{{ cert.renewalNotes }}</dd></div>
            }
            @if (cert.reminder) {
              <div class="span-3"><dt class="label">Reminders</dt><dd>{{ cert.reminder }} · <button class="linkbtn" type="button" (click)="seeReminders()">See its reminders</button></dd></div>
            }
          </dl>
        </div>
        @if (cert.expiresOn) {
~~~~

In `client/src/app/fields/types/certificate.ts`, replace:

~~~~ts
})
export class CertificateDisplay {
  private readonly now = inject(CLOCK);

  /** One certificate, or a list's certificates. */
  readonly value = input<unknown>();
~~~~

with:

~~~~ts
})
export class CertificateDisplay {
  private readonly now = inject(CLOCK);
  private readonly context = inject(RecordContext, { optional: true });
  private readonly document = inject(DOCUMENT);

  /** One certificate, or a list's certificates. */
  readonly value = input<unknown>();
~~~~

In `client/src/app/fields/types/certificate.ts`, replace:

~~~~ts
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          renewalNotes: member(item, 'renewalNotes'),
        };
      }),
  );
}
~~~~

with:

~~~~ts
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          renewalNotes: member(item, 'renewalNotes'),
          reminder: fieldReminderLine(this.context?.reminders?.() ?? [], member(item, 'id'), isoDay(this.now())),
        };
      }),
  );

  /** Goes to the record's Reminders section and its heading. */
  protected seeReminders(): void {
    const section = this.document.getElementById('sec-panel-reminders');
    section?.scrollIntoView?.({ block: 'start' });
    section?.querySelector<HTMLElement>('.rsec__title')?.focus({ preventScroll: true });
  }
}
~~~~

In `client/src/app/fields/types/secret.ts`, replace:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { SecretValue } from '../secret-value';
import { asArray, asRecord, member, uniqueId } from '../values';
import { expiresText } from './certificate';
~~~~

with:

~~~~ts
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CLOCK, isoDay } from '../../shared/dates';
import { ExpiryTag } from '../../shared/expiry-tag';
import { fieldReminderLine } from '../../reminders/reminder-view';
import { Icon } from '../../shared/icon';
import type { FieldShape } from '../field-type';
import { RecordContext } from '../record-context';
import { SecretValue } from '../secret-value';
import { asArray, asRecord, member, uniqueId } from '../values';
import { expiresText } from './certificate';
~~~~

In `client/src/app/fields/types/secret.ts`, replace:

~~~~ts
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly hasStoredValue: boolean;
}

/**
 * Secrets as plates: name, used by, location, owner, expiry with its days tag, and the value. The value itself is
 * never part of the record; the plate only knows whether one is stored (SecretValue).
 */
@Component({
  selector: 'app-secret-display',
~~~~

with:

~~~~ts
  readonly expiresOn: string | null;
  readonly expires: string | null;
  readonly hasStoredValue: boolean;
  readonly reminder: string | null;
}

/**
 * Secrets as plates: name, used by, location, owner, expiry with its days tag, and the value. The value itself is
 * never part of the record; the plate only knows whether one is stored (SecretValue). On a record page it says where its
 * reminder stands (sub-project 5b).
 */
@Component({
  selector: 'app-secret-display',
~~~~

In `client/src/app/fields/types/secret.ts`, replace:

~~~~ts
            @if (secret.expires) {
              <div><dt class="label">Expires</dt><dd>{{ secret.expires }}</dd></div>
            }
            <div class="span-3">
              <dt class="label">Value</dt>
              <dd>
~~~~

with:

~~~~ts
            @if (secret.expires) {
              <div><dt class="label">Expires</dt><dd>{{ secret.expires }}</dd></div>
            }
            @if (secret.reminder) {
              <div class="span-3"><dt class="label">Reminders</dt><dd>{{ secret.reminder }} · <button class="linkbtn" type="button" (click)="seeReminders()">See its reminders</button></dd></div>
            }
            <div class="span-3">
              <dt class="label">Value</dt>
              <dd>
~~~~

In `client/src/app/fields/types/secret.ts`, replace:

~~~~ts
})
export class SecretDisplay {
  private readonly now = inject(CLOCK);

  /** One secret, or a list's secrets. */
  readonly value = input<unknown>();
~~~~

with:

~~~~ts
})
export class SecretDisplay {
  private readonly now = inject(CLOCK);
  private readonly context = inject(RecordContext, { optional: true });
  private readonly document = inject(DOCUMENT);

  /** One secret, or a list's secrets. */
  readonly value = input<unknown>();
~~~~

In `client/src/app/fields/types/secret.ts`, replace:

~~~~ts
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          hasStoredValue: asRecord(item)?.['hasStoredValue'] === true,
        };
      }),
  );
}
~~~~

with:

~~~~ts
          expiresOn: expiresOn && /^\d{4}-\d{2}-\d{2}$/.test(expiresOn) ? expiresOn : null,
          expires: expiresOn ? expiresText(this.now(), expiresOn) : null,
          hasStoredValue: asRecord(item)?.['hasStoredValue'] === true,
          reminder: fieldReminderLine(this.context?.reminders?.() ?? [], member(item, 'id'), isoDay(this.now())),
        };
      }),
  );

  /** Goes to the record's Reminders section and its heading. */
  protected seeReminders(): void {
    const section = this.document.getElementById('sec-panel-reminders');
    section?.scrollIntoView?.({ block: 'start' });
    section?.querySelector<HTMLElement>('.rsec__title')?.focus({ preventScroll: true });
  }
}
~~~~

In `client/src/app/records/record-plate.ts`, replace:

~~~~ts
      <div class="plate__foot">
        <span class="meta"><app-icon name="history" size="xs" />Last changed {{ changed() }} by {{ r.updatedBy }}</span>
        <span class="meta">
          @let status = review();
          <span class="stag" [class.stag--crit]="status.tone === 'crit'" [class.stag--outline-warn]="status.tone === 'warn'" [class.stag--go]="status.tone === 'go'" [class.stag--quiet]="status.tone === 'quiet'">
            <span>{{ status.label }}</span>
~~~~

with:

~~~~ts
      <div class="plate__foot">
        <span class="meta"><app-icon name="history" size="xs" />Last changed {{ changed() }} by {{ r.updatedBy }}</span>
        <span class="meta">
          @if (reminderTag(); as tag) {
            <a class="stag stag--link" [class.stag--warn]="!tag.acknowledged" [class.stag--ack]="tag.acknowledged" [routerLink]="[]" fragment="sec-panel-reminders" [attr.aria-label]="(tag.acknowledged ? 'Reminder acknowledged, ' : 'Reminder open, ') + tag.text">
              <span>{{ tag.acknowledged ? 'Reminder acknowledged' : 'Reminder open' }}</span><span>{{ tag.text }}</span>
            </a>
          }
          @let status = review();
          <span class="stag" [class.stag--crit]="status.tone === 'crit'" [class.stag--outline-warn]="status.tone === 'warn'" [class.stag--go]="status.tone === 'go'" [class.stag--quiet]="status.tone === 'quiet'">
            <span>{{ status.label }}</span>
~~~~

In `client/src/app/records/record-plate.ts`, replace:

~~~~ts
        </span>
      </div>
    </header>
  `,
})
export class RecordPlate {
~~~~

with:

~~~~ts
        </span>
      </div>
    </header>
  `,
  styles: `
    .stag--link { text-decoration: none; }
    .stag--link:hover { box-shadow: inset 0 calc(-1 * var(--line-2)) 0 currentColor; }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
  `,
})
export class RecordPlate {
~~~~

In `client/src/app/records/record-plate.ts`, replace:

~~~~ts

  /** A line under a pinned field, by its key ("Instance MSSQLSERVER, port 1433" under a database's name). */
  readonly pinnedNotes = input<Readonly<Record<string, string>>>({});

  /** A system's own class; a component takes its system's. */
  protected readonly classCode = computed(() => (this.record().kind === 'system' ? this.record().classCode : this.system()?.classCode) ?? null);
~~~~

with:

~~~~ts

  /** A line under a pinned field, by its key ("Instance MSSQLSERVER, port 1433" under a database's name). */
  readonly pinnedNotes = input<Readonly<Record<string, string>>>({});

  /** The record's soonest reminder still open (or acknowledged), as its tag: it links to the Reminders section. */
  readonly reminderTag = input<{ readonly acknowledged: boolean; readonly text: string } | null>(null);

  /** A system's own class; a component takes its system's. */
  protected readonly classCode = computed(() => (this.record().kind === 'system' ? this.record().classCode : this.system()?.classCode) ?? null);
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { type AddedReview, apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordResponse, type TemplateVersion } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { RecordContext } from '../fields/record-context';
import { member } from '../fields/values';
import { formatDay, formatMoment } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { isNotFound, loadFailure } from '../shared/problems';
import { SEEDED_TEMPLATES } from '../shared/template-codes';
~~~~

with:

~~~~ts
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationSkipped, Router, RouterLink } from '@angular/router';
import { filter, map } from 'rxjs';
import { type AddedReview, apiBase, type Attachment, type KnowledgeEntry, type RecordLink, type RecordReminders, type RecordResponse, type Reminder, type TemplateVersion } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { FIELD_TYPE_REGISTRY } from '../fields/field-type';
import { provideFieldTypes } from '../fields/field-types';
import { RecordContext } from '../fields/record-context';
import { member } from '../fields/values';
import { AcknowledgeDialog } from '../reminders/acknowledge-dialog';
import { RecordRemindersSection } from '../reminders/record-reminders';
import { kindLabel, plateTag, quietUntil } from '../reminders/reminder-view';
import { formatDay, formatMoment, formatShortDay, isoDay } from '../shared/dates';
import { Handover } from '../shared/handover';
import { Icon, type IconName } from '../shared/icon';
import { LookupsService } from '../shared/lookups.service';
import { isNotFound, loadFailure } from '../shared/problems';
import { SEEDED_TEMPLATES } from '../shared/template-codes';
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts

const NO_NOTES: Readonly<Record<string, string>> = {};

/** An entry in the section outline. */
interface OutlineItem {
  readonly id: string;
~~~~

with:

~~~~ts

const NO_NOTES: Readonly<Record<string, string>> = {};

/** What the page says when it was opened from a reminder email's Acknowledge link. */
interface LinkNotice {
  readonly tone: 'new' | 'go';
  readonly icon: IconName;
  readonly small: string;
  readonly title: string;
  readonly text: string;
  readonly seeIt: boolean;
}

/** An entry in the section outline. */
interface OutlineItem {
  readonly id: string;
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
 * and the record shown by type (empty ones set aside), then components, links, attachments and knowledge entries. An
 * address ending in #kb-0031 opens that entry and scrolls to it. The field displays share the record's id and
 * attachments through RecordContext. The template's sections are `sec-<key>`; the page's own are `sec-panel-…`, which
 * no section key can produce (keys have no hyphen).
 */
@Component({
  selector: 'app-record-page',
  imports: [AddLinkDialog, ArchiveDialog, AttachmentsPanel, ComponentsTable, CreateDialog, DatabaseRack, DeleteFileDialog, ExportDialog, Icon, KnowledgeDialog, KnowledgeEntries, LinksList, OnCall, RecordPlate, RecordSection, RemoveLinkDialog, ReviewDialog, RouterLink],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

with:

~~~~ts
 * and the record shown by type (empty ones set aside), then components, links, attachments and knowledge entries. An
 * address ending in #kb-0031 opens that entry and scrolls to it. The field displays share the record's id and
 * attachments through RecordContext. The template's sections are `sec-<key>`; the page's own are `sec-panel-…`, which
 * no section key can produce (keys have no hyphen). Last come the record's reminders (sub-project 5b), with the plate's
 * reminder tag; an email's Acknowledge link (`?acknowledge=<reminder>`) opens the Acknowledge dialog for an Editor, after
 * sign-in as any page, or says why it can't (already acknowledged, closed, a Reader).
 */
@Component({
  selector: 'app-record-page',
  imports: [
    AcknowledgeDialog,
    AddLinkDialog,
    ArchiveDialog,
    AttachmentsPanel,
    ComponentsTable,
    CreateDialog,
    DatabaseRack,
    DeleteFileDialog,
    ExportDialog,
    Icon,
    KnowledgeDialog,
    KnowledgeEntries,
    LinksList,
    OnCall,
    RecordPlate,
    RecordRemindersSection,
    RecordSection,
    RemoveLinkDialog,
    ReviewDialog,
    RouterLink,
  ],
  // The field types (and every display) load with the record screens, not with the sign-in page.
  providers: [provideFieldTypes(), { provide: RecordContext, useExisting: forwardRef(() => RecordPage) }],
  changeDetection: ChangeDetectionStrategy.OnPush,
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
  private readonly title = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  protected readonly lookups = inject(LookupsService);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly knowledge = viewChild(KnowledgeEntries);
~~~~

with:

~~~~ts
  private readonly title = inject(Title);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  private readonly acknowledgeLink = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map((params) => params.get('acknowledge'))));
  private readonly ackDialog = viewChild(AcknowledgeDialog);
  protected readonly lookups = inject(LookupsService);
  private readonly types = inject(FIELD_TYPE_REGISTRY);
  private readonly knowledge = viewChild(KnowledgeEntries);
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
  });
  protected readonly files = httpResource<Attachment[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/attachments`);

  readonly recordId = computed(() => this.id());
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));

  protected readonly loaded = computed(() => (this.record.hasValue() ? this.record.value() : undefined));
  protected readonly parentSystem = computed(() => (this.system.hasValue() ? this.system.value() : undefined));
~~~~

with:

~~~~ts
  });
  protected readonly files = httpResource<Attachment[]>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/attachments`);

  /** The record's reminders (sub-project 5b). */
  protected readonly remindersData = httpResource<RecordReminders>(() => `${apiBase}/records/${encodeURIComponent(this.id())}/reminders`);

  readonly recordId = computed(() => this.id());
  readonly attachments = computed(() => (this.files.hasValue() ? this.files.value() : []));
  /** The reminders as read; anything else (a failed read) shows no section. */
  protected readonly remindersRead = computed(() => {
    const read = this.remindersData.hasValue() ? this.remindersData.value() : undefined;
    return read && Array.isArray(read.items) ? read : undefined;
  });

  readonly reminders = computed(() => this.remindersRead()?.items ?? []);
  protected readonly reminderTag = computed(() => (this.loaded()?.isArchived ? null : plateTag(this.reminders())));

  /** What the page says after an email's Acknowledge link brought someone here. */
  protected readonly linkNotice = signal<LinkNotice | null>(null);

  protected readonly loaded = computed(() => (this.record.hasValue() ? this.record.value() : undefined));
  protected readonly parentSystem = computed(() => (this.system.hasValue() ? this.system.value() : undefined));
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
      items.push({ id: 'sec-panel-knowledge', label: 'Problems', count: this.entryList().length });
    }

    return items;
  });

~~~~

with:

~~~~ts
      items.push({ id: 'sec-panel-knowledge', label: 'Problems', count: this.entryList().length });
    }

    if (this.remindersRead()) {
      items.push({ id: 'sec-panel-reminders', label: 'Reminders', count: this.reminders().filter((i) => i.state !== 'closed').length });
    }

    return items;
  });

~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
        }
      });

    // The outline marks the section in view (where the browser can tell).
    afterRenderEffect((onCleanup) => {
      this.outline();
~~~~

with:

~~~~ts
        }
      });

    // An email's Acknowledge link: once the record and its reminders are here, the dialog opens (for an Editor and a
    // reminder still open), or the page says why not; the link then leaves the address, so a reload doesn't open it again.
    effect(() => {
      const reminderId = this.acknowledgeLink();
      const record = this.loaded();
      const reminders = this.remindersRead();
      if (!reminderId || !record || !reminders) {
        return;
      }

      untracked(() => this.followLink(reminderId, record, reminders));
    });

    // The outline marks the section in view (where the browser can tell).
    afterRenderEffect((onCleanup) => {
      this.outline();
~~~~

In `client/src/app/records/record-page.ts`, replace:

~~~~ts
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#rec-title')?.focus(), { injector: this.injector });
  }

  /** The number of the next section after the template's (and the rack's): "07". */
  protected number(offset: number): string {
    return String(this.sections().length + (this.rack() !== null ? 1 : 0) + offset).padStart(2, '0');
~~~~

with:

~~~~ts
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#rec-title')?.focus(), { injector: this.injector });
  }

  /** The Reminders section's number, after the page's other panels. */
  protected readonly remindersNumber = computed(() =>
    this.number(1 + (this.otherComponents().length > 0 ? 1 : 0) + (this.hasLinks() ? 1 : 0) + (this.hasFiles() ? 1 : 0) + (this.hasKnowledge() ? 1 : 0)),
  );

  /** Opens the Acknowledge dialog on one of the record's reminders. */
  protected acknowledge(reminder: Reminder): void {
    const record = this.loaded();
    if (!record) {
      return;
    }

    void this.ackDialog()?.open({
      recordId: record.id,
      recordName: record.name,
      systemName: record.kind === 'component' ? (record.systemName ?? record.name) : record.name,
      component: record.kind === 'component',
      subject: reminder.subject,
      fieldKey: reminder.fieldKey,
      itemId: reminder.itemId,
      dueOn: reminder.dueOn,
      reminderId: reminder.id,
    });
  }

  /** A reminder was acknowledged: the reminders are read again, and the notice from an email's link has done its work. */
  protected acknowledged(): void {
    this.remindersData.reload();
    if (this.linkNotice()?.tone === 'new') {
      this.linkNotice.set(null);
    }
  }

  private followLink(reminderId: string, record: RecordResponse, reminders: RecordReminders): void {
    void this.router.navigate([], { queryParams: { acknowledge: null }, queryParamsHandling: 'merge', replaceUrl: true, preserveFragment: true });
    const reminder = reminders.items.find((i) => i.id === reminderId);
    const seeIt = (title: string, text: string, tone: 'new' | 'go' = 'new', icon: IconName = 'mail', small = 'From email'): LinkNotice => ({ tone, icon, small, title, text, seeIt: true });
    if (!reminder) {
      this.linkNotice.set(seeIt('This reminder isn’t on this record', `The link may be from an email about another record, or the reminder was removed. ${record.name}’s reminders are below.`));
    } else if (reminder.state === 'closed') {
      const closed = reminder.closed;
      const why =
        closed?.reason === 'renewed' ? `its date was changed${closed.by ? ` by ${closed.by}` : ''}` : closed?.reason === 'reviewed' ? `${record.name} was marked reviewed${closed.by ? ` by ${closed.by}` : ''}` : 'it closed';
      this.linkNotice.set(seeIt('This reminder is closed', `On ${formatShortDay((closed?.at ?? '').slice(0, 10) || reminder.dueOn)} ${why}, so there is nothing to acknowledge.`, 'go', 'check', 'Done'));
    } else if (reminder.state === 'acknowledged') {
      const last = reminder.events.filter((e) => e.kind === 'acknowledged').at(-1)!;
      const day = last.at.slice(0, 10) === isoDay(new Date()) ? 'today' : `on ${formatShortDay(last.at.slice(0, 10))}`;
      const at = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(last.at));
      const until = quietUntil(last, reminder).replace('Quiet ', '');
      this.linkNotice.set(seeIt(`${last.by} already acknowledged this ${day} at ${at}`, `“${last.note}” It stays quiet ${until}. Nothing more to do unless the plan changes.`, 'go', 'check', 'Done'));
    } else if (record.isArchived) {
      this.linkNotice.set(seeIt(`${record.name} is archived`, 'Its reminders close at the next run. Restore it to acknowledge them.', 'new', 'archive', 'Archived'));
    } else if (!this.canEdit()) {
      const owner = record.ownerName ?? this.parentSystem()?.ownerName;
      this.linkNotice.set(
        seeIt('Only Editors can acknowledge reminders', `You can read ${record.name} and its reminders. To record what was done, ask ${owner ? `${owner}, the owner, or ` : ''}an Editor to acknowledge it.`, 'new', 'lock', 'Editors'),
      );
    } else {
      const what = reminder.subject === 'review' ? 'overdue review' : kindLabel(reminder).toLowerCase();
      this.linkNotice.set({
        tone: 'new',
        icon: 'mail',
        small: 'From email',
        title: 'Opened from a reminder email',
        text: `The dialog is open for the ${what} the email named. Close it to read ${record.name} first; Acknowledge stays in the Reminders section below.`,
        seeIt: false,
      });
      afterNextRender(() => this.acknowledge(reminder), { injector: this.injector });
    }
  }

  /** The number of the next section after the template's (and the rack's): "07". */
  protected number(offset: number): string {
    return String(this.sections().length + (this.rack() !== null ? 1 : 0) + offset).padStart(2, '0');
~~~~

In `client/src/app/records/record-page.html`, replace:

~~~~html
      </div>
    }

    <app-record-plate [record]="r" [system]="parentSystem()" [facts]="facts()" [pinnedNotes]="pinnedNotes()" />

    <div class="record">
      <div class="record__main">
~~~~

with:

~~~~html
      </div>
    }

    <app-acknowledge-dialog (acknowledged)="acknowledged()" />

    @if (linkNotice(); as notice) {
      <section class="notice" [class.notice--go]="notice.tone === 'go'" [class.notice--new]="notice.tone === 'new'" aria-labelledby="link-title">
        <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon [name]="notice.icon" size="md" /></span><span class="notice__small">{{ notice.small }}</span></div>
        <div class="notice__txt">
          <h2 id="link-title" tabindex="-1">{{ notice.title }}</h2>
          <p>{{ notice.text }}</p>
        </div>
        @if (notice.seeIt) {
          <div class="notice__act"><a class="btn btn--sm" [routerLink]="[]" fragment="sec-panel-reminders">See its reminders</a></div>
        }
      </section>
    }

    <app-record-plate [record]="r" [system]="parentSystem()" [facts]="facts()" [pinnedNotes]="pinnedNotes()" [reminderTag]="reminderTag()" />

    <div class="record">
      <div class="record__main">
~~~~

In `client/src/app/records/record-page.html`, replace:

~~~~html
            </div>
          </section>
        }
      </div>

      <app-on-call [record]="r" [system]="parentSystem()" [entries]="entryList()" [connect]="connect()" [needs]="needs()" [restore]="restore()" />
~~~~

with:

~~~~html
            </div>
          </section>
        }

        @if (remindersRead(); as reminders) {
          <app-record-reminders [reminders]="reminders" [number]="remindersNumber()" [name]="r.name" [canEdit]="canEdit() && !r.isArchived" (acknowledge)="acknowledge($event)" />
        }
      </div>

      <app-on-call [record]="r" [system]="parentSystem()" [entries]="entryList()" [connect]="connect()" [needs]="needs()" [restore]="restore()" />
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  795 passed (795)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/fields/record-context.ts client/src/app/fields/types/certificate.ts client/src/app/fields/types/secret.ts client/src/app/records/record-page.html client/src/app/records/record-page.ts client/src/app/records/record-plate.ts client/src/app/reminders/record-reminders.ts client/src/app/reminders/reminder-thread.ts client/src/app/reminders/reminder-view.ts
git add client/src/app/records/record-page.spec.ts client/src/app/reminders/reminder-view.spec.ts
git commit -q -F - <<'EOF'
feat(client): a record's reminders: the Reminders section with each reminder's ladder and history, the plate's reminder tag, each certificate's and secret's reminders line, and the email's Acknowledge link

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 13: The Reminder settings page

Decision 108 (spec 5 section 3 "Reminders settings"; the approved sample `reminders-admin.html`). `/settings/reminders` (Administrators, loaded when first opened, unsaved changes protected as on the Export theme page): Sending (the switch), the mail relay (host, port, security as three plates, user name, and the password only ever "Password set" with Change and Remove, or a field), the sender and the public address, the run time with the server's zone, the windows as chips with their ladder (`ReminderWindows`), the overdue repeat, and Send a test email (to the Administrator's own address, with what happened); beside them how reminders stand (`ReminderStatus`: on or off, the last run, the next, digests waiting, the last 30 days). Settings the configuration sets are read-only and say their key. Saving sends every setting with the version read; the API's reasons go to their fields. The account menu gains Reminder settings and Reminders log, marking the page it is on.

**Files:**
- Create: `client/src/app/settings/reminder-settings-page.html`, `client/src/app/settings/reminder-settings-page.ts`, `client/src/app/settings/reminder-status.ts`, `client/src/app/settings/reminder-windows.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/shell/shell.ts`
- Test: `client/src/app/settings/reminder-settings-page.spec.ts`, `client/src/app/shell/shell.spec.ts`

- [ ] **Step 1: Write the failing tests**

Create `client/src/app/settings/reminder-settings-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { ReminderSettings } from '../api/types';
import { clockTime } from '../reminders/reminder-view';
import { reminderSettings } from '../reminders/testing';
import { CLOCK } from '../shared/dates';
import { UnsavedChanges } from '../shared/unsaved-changes';
import { supportDialogs, words } from '../testing';
import { ReminderSettingsPage } from './reminder-settings-page';
import { statusMoment } from './reminder-status';

const URL = '/api/v1/settings/reminders';
const TEST = '/api/v1/settings/reminders/test';

describe('the Reminder settings page', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: CLOCK, useValue: () => new Date('2026-10-03T14:32:00Z') }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(settings: ReminderSettings = reminderSettings()) {
    const fixture = TestBed.createComponent(ReminderSettingsPage);
    http.expectOne(URL).flush(settings);
    await fixture.whenStable();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function type(page: HTMLElement, selector: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function button(page: HTMLElement, name: string): HTMLButtonElement {
    return [...page.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!;
  }

  it('shows the saved settings, the password only as set, and how reminders stand', async () => {
    const { page } = await open();

    expect(page.querySelector('#on-sw')!.getAttribute('aria-checked')).toBe('true');
    expect(page.querySelector<HTMLInputElement>('#host')!.value).toBe('smtp-relay.corp.riverton.example');
    expect(page.querySelector<HTMLInputElement>('#port')!.value).toBe('587');
    expect(page.querySelector<HTMLInputElement>('input[name="security"][value="startTls"]')!.checked).toBe(true);
    expect(page.querySelector<HTMLInputElement>('#user')!.value).toBe('svc-vitals-mail');
    expect(page.querySelector('#pw-new')).toBeNull();
    expect(words(page.querySelector('.pwset'))).toBe('Password set Change Remove');
    expect(page.querySelector<HTMLInputElement>('#runat')!.value).toBe('07:00');
    expect([...page.querySelectorAll('.wchip')].map(words)).toEqual(['90 days', '30 days', '7 days', 'On the day']);
    expect(page.querySelector<HTMLInputElement>('#rep')!.value).toBe('7');
    expect(words(page.querySelector('#runat-help'))).toContain('The server’s time (Central Standard Time).');
    expect(page.querySelector('#test-help')!.textContent!.replace(/\s+/g, ' ').trim()).toBe('Sends a short message to marcus.lee@riverton.example, your account’s address, through the relay above. It uses what’s on this page, saved or not.');

    const status = page.querySelector('app-reminder-status')!;
    expect(words(status.querySelector('h2'))).toBe('Reminders are on');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual([
      `Last run ${statusMoment('2026-10-03T12:00:00Z', new Date('2026-10-03T14:32:00Z'))} On vitals-app-02 · nothing new was due · 1 delivery retried · 1 not delivered`,
      `Next run ${statusMoment('2026-10-04T12:00:00Z', new Date('2026-10-03T14:32:00Z'))}`,
      'Waiting 1 not delivered fleet@riverton.example, tried twice. See it in the log',
      'Last 30 days 38 digests to 11 people · 6 acknowledged',
    ]);
    expect(status.querySelector('dl a')!.getAttribute('href')).toBe('/settings/reminders/log?state=notDelivered');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(page.querySelector('.notice')).toBeNull();
  });

  it('says reminders are off and haven’t run yet', async () => {
    const { page } = await open(reminderSettings({ enabled: false, status: { lastRun: null, nextRunAt: null, waiting: 0, firstWaiting: null, firstWaitingAttempts: 0, digestsLast30Days: 0, peopleLast30Days: 0, acknowledgedLast30Days: 0 } }));

    expect(page.querySelector('#on-sw')!.getAttribute('aria-checked')).toBe('false');
    const status = page.querySelector('app-reminder-status')!;
    expect(words(status.querySelector('.splate__txt'))).toBe('Reminders are off No emails are sent. The dashboard and each record still show what’s due.');
    expect([...status.querySelectorAll('dl > div')].map(words)).toEqual(['Last run None yet', 'Next run When you turn them on and save']);
  });

  it('saves every setting with the version it read, the password left alone, and says so', async () => {
    const { fixture, page } = await open(reminderSettings({ enabled: false }));
    page.querySelector<HTMLButtonElement>('#on-sw')!.click();
    type(page, '#host', '  smtp2.riverton.example ');
    page.querySelector<HTMLInputElement>('input[name="security"][value="tls"]')!.click();
    type(page, '#port', '465');
    type(page, '#rep', '14');
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body).toEqual({
      enabled: true,
      smtp: { host: 'smtp2.riverton.example', port: 465, security: 'tls', userName: 'svc-vitals-mail', password: null },
      senderName: 'VITALS',
      senderAddress: 'vitals@riverton.example',
      publicBaseUrl: 'https://vitals.riverton.example',
      runAt: '07:00',
      windows: [90, 30, 7],
      overdueRepeatDays: 14,
      expectedVersion: 3,
    });
    request.flush(reminderSettings({ smtp: { host: 'smtp2.riverton.example', port: 465, security: 'tls', userName: 'svc-vitals-mail', passwordSet: true }, overdueRepeatDays: 14, version: 4 }));
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--go'))).toBe('Saved Reminder settings saved. The next run uses them.');
    expect(document.activeElement?.id).toBe('rn-saved');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('changes the password only when one is typed, and removes it on request', async () => {
    const { fixture, page } = await open();
    button(page, 'Change').click();
    await fixture.whenStable();
    expect(document.activeElement?.id).toBe('pw-new');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');

    type(page, '#pw-new', 'n3w-relay-pass');
    await fixture.whenStable();
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');
    button(page, 'Keep the saved one').click();
    await fixture.whenStable();
    expect(page.querySelector('#pw-new')).toBeNull();
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');

    button(page, 'Remove').click();
    await fixture.whenStable();
    expect(words(page.querySelector('.pwset'))).toBe('Removed when you save Undo');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const removing = http.expectOne({ method: 'PUT', url: URL });
    expect(removing.request.body.smtp.password).toBe('');
    removing.flush(reminderSettings({ smtp: { host: 'smtp-relay.corp.riverton.example', port: 587, security: 'startTls', userName: null, passwordSet: false }, version: 4 }));
    await fixture.whenStable();

    expect(page.querySelector('#pw-new')).not.toBeNull();
    type(page, '#pw-new', 'n3w-relay-pass');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const setting = http.expectOne({ method: 'PUT', url: URL });
    expect(setting.request.body.smtp.password).toBe('n3w-relay-pass');
    setting.flush(reminderSettings({ version: 5 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#pw-new')).toBeNull();
  });

  it('puts the API’s reasons by their fields', async () => {
    const { fixture, page } = await open();
    type(page, '#host', '');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http
      .expectOne({ method: 'PUT', url: URL })
      .flush({ title: 'One or more validation errors occurred.', errors: { 'smtp.host': ['Enter the mail relay’s host to turn reminders on.'], 'windows[1]': ['Use a number of days from 1 to 365.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(page.querySelector('#host')!.getAttribute('aria-invalid')).toBe('true');
    expect(words(page.querySelector('#host-err'))).toBe('Enter the mail relay’s host to turn reminders on.');
    expect(words(page.querySelector('app-reminder-windows .ferror'))).toBe('Use a number of days from 1 to 365.');
    expect(words(page.querySelector('.notice--err h2'))).toBe('The settings weren’t saved.');
    expect(document.activeElement?.id).toBe('rn-unsaved');

    type(page, '#host', 'smtp.riverton.example');
    await fixture.whenStable();
    expect(page.querySelector('#host')!.getAttribute('aria-invalid')).toBeNull();
  });

  it('says when someone else saved first, and loads theirs on request', async () => {
    const { fixture, page } = await open();
    type(page, '#rep', '3');
    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http.expectOne({ method: 'PUT', url: URL }).flush({ title: 'Someone else changed the reminder settings. Reload them and try again.', currentVersion: 4 }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(words(page.querySelector('.notice--err'))).toBe('Not saved The settings weren’t saved. Someone else changed the reminder settings. Reload them and try again. Load the saved settings');
    page.querySelector<HTMLButtonElement>('.notice--err .btn')!.click();
    http.expectOne(URL).flush(reminderSettings({ overdueRepeatDays: 10, version: 4 }));
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#rep')!.value).toBe('10');
    expect(page.querySelector('.notice--err')).toBeNull();
  });

  it('shows what the server’s configuration sets as read-only, with its key', async () => {
    const { fixture, page } = await open(reminderSettings({ enabled: false, configured: ['enabled', 'smtp.host', 'smtp.password', 'windows'], configurationProblems: ['Reminders:Smtp:Port isn’t a port number, so the saved one is used.'] }));

    expect(words(page.querySelector('.notice--new h2'))).toBe('Some settings come from the server’s configuration');
    expect(words(page.querySelector('.notice--new'))).toContain('so the 4 marked below are read-only here.');
    expect(words(page.querySelector('.notice--new .ferror'))).toBe('Reminders:Smtp:Port isn’t a port number, so the saved one is used.');
    expect(page.querySelector<HTMLInputElement>('#host')!.readOnly).toBe(true);
    expect([...page.querySelectorAll('.cfgkey')].map(words)).toEqual(['Reminders:Enabled', 'Reminders:Smtp:Host']);
    expect(words(page.querySelector('.pwset'))).toBe('Password set');
    expect(page.querySelector('.wchip__x')).toBeNull();
    expect(page.querySelector('#win-add')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#port')!.readOnly).toBe(false);

    const toggle = page.querySelector<HTMLButtonElement>('#on-sw')!;
    expect(toggle.getAttribute('aria-disabled')).toBe('true');
    toggle.click();
    await fixture.whenStable();
    expect(toggle.getAttribute('aria-checked')).toBe('false');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
  });

  it('adds and removes windows, longest first, and says why it can’t', async () => {
    const { fixture, page } = await open();
    const add = (days: string) => {
      type(page, '#win-add', days);
      button(page, 'Add').click();
    };

    add('14');
    await fixture.whenStable();
    expect([...page.querySelectorAll('.wchip')].map(words)).toEqual(['90 days', '30 days', '14 days', '7 days', 'On the day']);
    expect(page.querySelector('app-reminder-windows .ladder')!.getAttribute('aria-label')).toBe('Reminders at 90 days, 30 days, 14 days, 7 days, and on the day.');
    expect(page.querySelector<HTMLInputElement>('#win-add')!.value).toBe('');

    add('30');
    await fixture.whenStable();
    expect(words(page.querySelector('app-reminder-windows [role="alert"]'))).toBe('There is a 30-day window already.');
    add('400');
    await fixture.whenStable();
    expect(words(page.querySelector('app-reminder-windows [role="alert"]'))).toBe('Use a number of days from 1 to 365.');

    for (const days of [90, 30, 14]) {
      page.querySelector<HTMLButtonElement>(`[aria-label="Remove the ${days}-day window"]`)!.click();
      await fixture.whenStable();
    }
    expect(page.querySelector('app-reminder-windows [role="alert"]')).toBeNull();
    page.querySelector<HTMLButtonElement>('[aria-label="Remove the 7-day window"]')!.click();
    await fixture.whenStable();
    expect(words(page.querySelector('app-reminder-windows [role="alert"]'))).toBe('Keep at least one window.');
    expect([...page.querySelectorAll('.wchip')].map(words)).toEqual(['7 days', 'On the day']);

    page.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    const request = http.expectOne({ method: 'PUT', url: URL });
    expect(request.request.body.windows).toEqual([7]);
    request.flush(reminderSettings({ windows: [7], version: 4 }));
    await fixture.whenStable();
  });

  it('sends a test email through the relay on the page, saved or not, and shows what happened', async () => {
    const { fixture, page } = await open();
    type(page, '#host', 'smtp2.riverton.example');
    button(page, 'Send a test email').click();
    const sent = http.expectOne({ method: 'POST', url: TEST });
    fixture.detectChanges();
    expect(button(page, 'Sending…').getAttribute('aria-disabled')).toBe('true');
    expect(sent.request.body.smtp.host).toBe('smtp2.riverton.example');
    expect(sent.request.body.expectedVersion).toBeUndefined();
    sent.flush({ delivered: true, to: 'marcus.lee@riverton.example', problem: null });
    // Once for the request to settle, once for the render the result schedules.
    await fixture.whenStable();
    await fixture.whenStable();
    expect(words(page.querySelector('.testres.is-ok'))).toBe(
      `Test email sent to marcus.lee@riverton.example at ${clockTime('2026-10-03T14:32:00Z')} The relay accepted it. If it isn’t in your inbox in a few minutes, check your junk folder, then ask whoever runs the relay to look for it in its log.`,
    );
    expect(words(page.querySelector('.savebar__status'))).toBe('Unsaved changes');

    button(page, 'Send a test email').click();
    http.expectOne({ method: 'POST', url: TEST }).flush({
      delivered: false,
      to: 'marcus.lee@riverton.example',
      problem: { kind: 'signInRefused', title: 'The relay refused the sign-in', advice: 'Check the user name and password with whoever runs the relay.', technical: '535 5.7.8 Authentication credentials invalid' },
    });
    await fixture.whenStable();
    expect(page.querySelector('.testres.is-ok')).toBeNull();
    expect(words(page.querySelector('.testres.is-fail'))).toBe('The relay refused the sign-in Check the user name and password with whoever runs the relay. 535 5.7.8 Authentication credentials invalid');
  });

  it('can’t send a test without an address of the Administrator’s own', async () => {
    const { fixture, page } = await open(reminderSettings({ yourEmail: null }));
    const send = button(page, 'Send a test email');
    expect(send.getAttribute('aria-disabled')).toBe('true');
    expect(words(page.querySelector('#test-help'))).toBe('Your account has no email address, so there is nowhere to send a test. An Administrator can add one with the users API.');

    send.click();
    await fixture.whenStable();
    http.expectNone(TEST);
  });

  it('discards changes, and asks before leaving with unsaved ones', async () => {
    const { fixture, page } = await open();
    const unsaved = TestBed.inject(UnsavedChanges);
    type(page, '#faddr', 'it-vitals@riverton.example');
    type(page, '#runat', '06:30');
    await fixture.whenStable();

    const staying = unsaved.canLeave();
    await fixture.whenStable();
    const dialog = page.querySelector<HTMLDialogElement>('app-leave-dialog dialog')!;
    expect(dialog.open).toBe(true);
    expect(words(dialog.querySelector('#leave-text'))).toBe('You have 2 unsaved changes to the reminder settings. VITALS doesn’t keep drafts, so leaving throws them away.');
    expect([...dialog.querySelectorAll('.changes li')].map(words)).toEqual(['Sender and links Sender address', 'When Send each day at']);
    [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Stay')!.click();
    expect(await staying).toBe(false);

    button(page, 'Discard changes').click();
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('#faddr')!.value).toBe('vitals@riverton.example');
    expect(words(page.querySelector('.savebar__status'))).toBe('No unsaved changes');
    expect(await unsaved.canLeave()).toBe(true);
  });

  it('says when the settings couldn’t be read, and tries again', async () => {
    const fixture = TestBed.createComponent(ReminderSettingsPage);
    http.expectOne(URL).flush(null, { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.notice--err h2'))).toBe('The reminder settings couldn’t be read.');
    expect(page.querySelector('form')).toBeNull();
    button(page, 'Try again').click();
    http.expectOne(URL).flush(reminderSettings());
    await fixture.whenStable();
    expect(page.querySelector('.notice--err')).toBeNull();
    expect(page.querySelector('form')).not.toBeNull();
  });
});
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
              { path: 'systems', component: Placeholder, data: { heading: 'Systems' } },
              { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' } },
              { path: 'search', component: Placeholder, data: { heading: 'Search' } },
            ],
          },
        ], withComponentInputBinding()),
~~~~

with:

~~~~ts
              { path: 'systems', component: Placeholder, data: { heading: 'Systems' } },
              { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' } },
              { path: 'search', component: Placeholder, data: { heading: 'Search' } },
              { path: 'settings/reminders', component: Placeholder, data: { heading: 'Reminder settings' } },
            ],
          },
        ], withComponentInputBinding()),
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('opens on the Export theme page and Sign out, with the first item focused', async () => {
      const { fixture, page, button } = await shell();

      button.click();
~~~~

with:

~~~~ts
      expect(page.querySelector('[role="menu"]')).toBeNull();
    });

    it('opens on the Administration pages and Sign out, with the first item focused', async () => {
      const { fixture, page, button } = await shell();

      button.click();
~~~~

In `client/src/app/shell/shell.spec.ts`, replace:

~~~~ts
      const menu = page.querySelector('[role="menu"]')!;
      expect(button.getAttribute('aria-expanded')).toBe('true');
      expect(menu.getAttribute('aria-labelledby')).toBe('account-button');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Export theme', 'Sign out']);
      expect(menu.querySelector('a[role="menuitem"]')?.getAttribute('href')).toBe('/settings/export-theme');
      expect(menu.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Administration');
      expect([...menu.children].every((child) => child.matches('[role="group"], [role="menuitem"], [role="separator"]'))).toBe(true);
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
~~~~

with:

~~~~ts
      const menu = page.querySelector('[role="menu"]')!;
      expect(button.getAttribute('aria-expanded')).toBe('true');
      expect(menu.getAttribute('aria-labelledby')).toBe('account-button');
      expect([...menu.querySelectorAll('[role="menuitem"]')].map((item) => item.textContent?.trim())).toEqual(['Export theme', 'Reminder settings', 'Reminders log', 'Sign out']);
      expect([...menu.querySelectorAll('a[role="menuitem"]')].map((item) => item.getAttribute('href'))).toEqual(['/settings/export-theme', '/settings/reminders', '/settings/reminders/log']);
      expect(menu.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Administration');
      expect([...menu.children].every((child) => child.matches('[role="group"], [role="menuitem"], [role="separator"]'))).toBe(true);
      expect(document.activeElement?.textContent?.trim()).toBe('Export theme');
    });

    it('marks the page it is on', async () => {
      const harness = await RouterTestingHarness.create();
      await harness.navigateByUrl('/settings/reminders');
      await harness.fixture.whenStable();
      const page = harness.fixture.nativeElement as HTMLElement;
      page.querySelector<HTMLButtonElement>('.user__btn')!.click();
      await harness.fixture.whenStable();

      const items = [...page.querySelectorAll('a[role="menuitem"]')];
      expect(items.map((item) => item.getAttribute('aria-current'))).toEqual([null, 'page', null]);
    });

    it('moves through the items with the arrow keys and closes on Escape, back on the button', async () => {
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./reminder-settings-page"
✘ [ERROR] Could not resolve "./reminder-status"
✘ [ERROR] TS2307: Cannot find module './reminder-settings-page' or its corresponding type declarations. 
✘ [ERROR] TS2307: Cannot find module './reminder-status' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The page, its parts, the route and the menu**

Create `client/src/app/settings/reminder-windows.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { ReminderLadder } from '../reminders/reminder-ladder';
import type { Ladder } from '../reminders/reminder-view';
import { Icon } from '../shared/icon';

/** The longest window the API takes, in days. */
export const MAX_WINDOW_DAYS = 365;

/**
 * The reminder windows (the approved sample reminders-admin.html): a chip for each window, longest first, each with ×,
 * the day itself as a fixed chip, and Days + Add; under them the ladder they make. Read-only when the server's
 * configuration sets them. What the page projects (the help, the server's error) goes between the chips and the ladder.
 */
@Component({
  selector: 'app-reminder-windows',
  imports: [Icon, ReminderLadder],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="wchips">
      @for (days of windows(); track days) {
        <span class="wchip">
          <span class="wchip__v">{{ days }}<small>days</small></span>
          @if (!locked()) {
            <button class="wchip__x" type="button" [attr.aria-label]="'Remove the ' + days + '-day window'" (click)="remove(days)"><app-icon name="x" size="xs" /></button>
          }
        </span>
      }
      <span class="wchip wchip--end"><span class="wchip__v">On the day</span></span>
      @if (!locked()) {
        <span class="wadd">
          <input #days class="input input--sm" id="win-add" type="text" inputmode="numeric" placeholder="Days" aria-label="Days before a date" (keydown.enter)="add($event, days)" />
          <button class="btn" type="button" (click)="add($event, days)"><app-icon name="plus" />Add</button>
        </span>
      }
    </div>
    @if (problem(); as problem) {
      <p class="ferror" role="alert"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p>
    }
    <ng-content />
    <div class="win-ladder"><app-reminder-ladder [ladder]="ladder()" /></div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: var(--s-2); }
    .wchips { display: flex; flex-wrap: wrap; gap: var(--s-2); align-items: center; }
    .wchip { display: inline-flex; align-items: stretch; height: var(--control-h); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); overflow: hidden; }
    .wchip__v { display: flex; align-items: baseline; gap: var(--s-1); padding: 0 var(--s-3); align-self: center; font: 700 var(--fs-xl)/1 var(--f-label); font-variant-numeric: tabular-nums; }
    .wchip__v small { font: 600 var(--fs-xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-steel); }
    .wchip__x { display: grid; place-items: center; width: var(--control-h-sm); border: 0; border-left: var(--line) solid var(--c-hairline); background: var(--c-panel); color: var(--c-steel); }
    .wchip__x:hover { color: var(--c-red); background: var(--c-red-soft); }
    .wchip__x:focus-visible { outline-offset: calc(-1 * var(--line-2)); }
    .wchip--end { border-style: dashed; color: var(--c-red); }
    .wchip--end .wchip__v { color: var(--c-red); font-size: var(--fs-md); }
    .wadd { display: inline-flex; align-items: center; }
    .wadd .input { width: var(--wadd-w); border-top-right-radius: 0; border-bottom-right-radius: 0; font-variant-numeric: tabular-nums; }
    .wadd .btn { border-top-left-radius: 0; border-bottom-left-radius: 0; border-left: 0; }
    .win-ladder { max-width: var(--ladder-max); margin-top: var(--s-2); }
  `,
})
export class ReminderWindows {
  /** The windows, longest first. */
  readonly windows = input.required<readonly number[]>();

  /** Set by the server's configuration: shown, not changed. */
  readonly locked = input(false);

  readonly windowsChange = output<number[]>();

  protected readonly problem = signal<string | null>(null);

  /** The ladder the windows make: a step for each, then the day itself. */
  protected readonly ladder = computed<Ladder>(() => {
    const stops = [
      ...this.windows().map((days) => ({ label: String(days), days: true, state: '' as const, sub: 'Reminder' })),
      { label: 'Date', days: false, state: 'end' as const, sub: 'On the day' },
    ];
    return { stops, needle: null, spoken: `Reminders at ${this.windows().map((d) => `${d} days`).join(', ')}, and on the day.` };
  });

  protected remove(days: number): void {
    if (this.windows().length === 1) {
      this.problem.set('Keep at least one window.');
      return;
    }

    this.problem.set(null);
    this.windowsChange.emit(this.windows().filter((w) => w !== days));
  }

  protected add(event: Event, input: HTMLInputElement): void {
    event.preventDefault();
    const text = input.value.trim();
    const days = Number(text);
    if (!/^\d+$/.test(text) || days < 1 || days > MAX_WINDOW_DAYS) {
      this.problem.set(`Use a number of days from 1 to ${MAX_WINDOW_DAYS}.`);
      return;
    }

    if (this.windows().includes(days)) {
      this.problem.set(`There is a ${days}-day window already.`);
      return;
    }

    this.problem.set(null);
    input.value = '';
    this.windowsChange.emit([...this.windows(), days].sort((a, b) => b - a));
  }
}
~~~~

Create `client/src/app/settings/reminder-status.ts`:

~~~~ts
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ReminderSettings } from '../api/types';
import { CLOCK } from '../shared/dates';

const dayFormat = new Intl.DateTimeFormat('en-US', { weekday: 'short', month: 'short', day: 'numeric' });
const timeFormat = new Intl.DateTimeFormat('en-US', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });

/** A moment as the status plate says it, in the reader's time: "Today, Sat Oct 3 at 07:00", "Tomorrow, Sun Oct 4 at 07:00". */
export function statusMoment(moment: string, now: Date): string {
  const at = new Date(moment);
  const day = (d: Date) => Math.floor((d.getTime() - d.getTimezoneOffset() * 60_000) / 86_400_000);
  const away = day(at) - day(now);
  const word = away === 0 ? 'Today, ' : away === 1 ? 'Tomorrow, ' : away === -1 ? 'Yesterday, ' : '';
  return `${word}${dayFormat.format(at).replace(',', '')} at ${timeFormat.format(at)}`;
}

/**
 * How reminders stand (the approved sample's status plate): on or off, the last run (where, what it did), the next, the
 * digests waiting to be tried again, and the last 30 days.
 */
@Component({
  selector: 'app-reminder-status',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="splate" aria-labelledby="sp-title">
      <div class="splate__head">
        <div class="splate__k" [class.is-on]="settings().enabled" aria-hidden="true">
          <span class="splate__big">{{ settings().enabled ? 'On' : 'Off' }}</span><span class="splate__small">{{ settings().enabled ? 'Sending' : 'Not sending' }}</span>
        </div>
        <div class="splate__txt">
          <h2 id="sp-title">{{ settings().enabled ? 'Reminders are on' : 'Reminders are off' }}</h2>
          <p>{{ settings().enabled ? 'Every day at ' + settings().runAt + ', from one server.' : 'No emails are sent. The dashboard and each record still show what’s due.' }}</p>
        </div>
      </div>
      <dl>
        <div>
          <dt class="label">Last run</dt>
          <dd>
            @if (settings().status.lastRun; as run) {
              {{ moment(run.startedAt) }}<small>{{ lastRun() }}</small>
            } @else {
              None yet
            }
          </dd>
        </div>
        <div>
          <dt class="label">Next run</dt>
          <dd>{{ next() }}</dd>
        </div>
        @if (settings().status.waiting > 0) {
          <div>
            <dt class="label">Waiting</dt>
            <dd>
              <span class="stag stag--outline-crit"><span>{{ settings().status.waiting }} not delivered</span></span>
              <small>{{ settings().status.firstWaiting }}{{ settings().status.waiting > 1 ? ' and others' : '' }}, tried {{ tries() }}. <a routerLink="/settings/reminders/log" [queryParams]="{ state: 'notDelivered' }">See it in the log</a></small>
            </dd>
          </div>
        }
        @if (settings().status.lastRun) {
          <div>
            <dt class="label">Last 30 days</dt>
            <dd>{{ thirty() }}</dd>
          </div>
        }
      </dl>
      <div class="splate__foot"><a routerLink="/settings/reminders/log">Open the reminders log</a></div>
    </section>
  `,
  styles: `
    .splate { background: var(--c-raised); border: var(--line-2) solid var(--c-plate-edge); border-radius: var(--r-2); box-shadow: var(--sh-1); overflow: hidden; }
    .splate__head { display: grid; grid-template-columns: auto minmax(0, 1fr); border-bottom: var(--line-2) solid var(--c-plate-edge); }
    .splate__k { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--s-1); min-width: var(--plate-block); padding: var(--s-3) var(--s-4); background: var(--c-block); color: var(--c-on-block); border-right: var(--line-2) solid var(--c-plate-edge); }
    .splate__big { font: 700 var(--fs-notice)/0.85 var(--f-label); }
    .splate__small { font: 700 var(--fs-3xs)/1.2 var(--f-label); letter-spacing: var(--tracking-wide); text-transform: uppercase; color: var(--c-on-block-dim); }
    .splate__k.is-on { background: var(--c-go); color: var(--c-on-go); }
    .splate__k.is-on .splate__small { color: var(--c-on-go); }
    .splate__txt { padding: var(--s-3) var(--s-4); display: flex; flex-direction: column; justify-content: center; gap: var(--s-1); font-size: var(--fs-sm); color: var(--c-steel); }
    .splate__txt h2 { font: 600 var(--fs-base)/1.35 var(--f-body); color: var(--c-ink); }
    dl { display: grid; margin: 0; }
    dl > div { display: grid; grid-template-columns: var(--splate-k) minmax(0, 1fr); gap: var(--s-3); padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); }
    dl > div:last-child { border-bottom: 0; }
    dd { margin: 0; min-width: 0; }
    dd small { display: block; color: var(--c-steel); font-size: var(--fs-xs); }
    .splate__foot { padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge); background: var(--c-panel); font-size: var(--fs-sm); }
    @media (max-width: 520px) {
      .splate__head { grid-template-columns: minmax(0, 1fr); }
      .splate__k { flex-direction: row; justify-content: flex-start; border-right: 0; border-bottom: var(--line-2) solid var(--c-plate-edge); padding: var(--s-2) var(--s-4); gap: var(--s-3); }
    }
  `,
})
export class ReminderStatus {
  private readonly now = inject(CLOCK);

  readonly settings = input.required<ReminderSettings>();

  protected moment(at: string): string {
    return statusMoment(at, this.now());
  }

  protected readonly lastRun = computed(() => {
    const run = this.settings().status.lastRun!;
    const parts = [
      `On ${run.server}`,
      run.state === 'running' ? 'still running' : run.digests === 0 ? 'nothing new was due' : `${run.digests === 1 ? '1 digest' : `${run.digests} digests`}`,
      ...(run.retried > 0 ? [`${run.retried === 1 ? '1 delivery' : `${run.retried} deliveries`} retried`] : []),
      ...(run.failed > 0 ? [`${run.failed} not delivered`] : []),
    ];
    return run.problem ? `${parts.join(' · ')}. ${run.problem}` : parts.join(' · ');
  });

  protected readonly next = computed(() => {
    const status = this.settings().status;
    return status.nextRunAt ? statusMoment(status.nextRunAt, this.now()) : 'When you turn them on and save';
  });

  protected readonly tries = computed(() => {
    const n = this.settings().status.firstWaitingAttempts;
    return n === 0 ? 'not yet' : n === 1 ? 'once' : n === 2 ? 'twice' : `${n} times`;
  });

  protected readonly thirty = computed(() => {
    const s = this.settings().status;
    return `${s.digestsLast30Days === 1 ? '1 digest' : `${s.digestsLast30Days} digests`} to ${s.peopleLast30Days === 1 ? '1 person' : `${s.peopleLast30Days} people`} · ${s.acknowledgedLast30Days} acknowledged`;
  });
}
~~~~

Create `client/src/app/settings/reminder-settings-page.ts`:

~~~~ts
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { ReminderSettings, ReminderSettingsRequest, SmtpSecurity, TestEmailResult } from '../api/types';
import type { Change } from '../records/edit/edit-model';
import { LeaveDialog } from '../records/edit/leave-dialog';
import { clockTime } from '../reminders/reminder-view';
import { RemindersService } from '../reminders/reminders.service';
import { CLOCK } from '../shared/dates';
import { Icon } from '../shared/icon';
import { actionFailure, loadFailure, validationErrors } from '../shared/problems';
import { UnsavedChanges, type UnsavedWork } from '../shared/unsaved-changes';
import { ReminderStatus } from './reminder-status';
import { ReminderWindows } from './reminder-windows';

/** The relay's password in the form: kept as saved, removed, or replaced with what was typed. */
type PasswordChoice = { readonly kind: 'keep' } | { readonly kind: 'remove' } | { readonly kind: 'set'; readonly value: string };

/** What the form holds; compared with the saved settings to know whether anything changed. */
interface ReminderForm {
  readonly enabled: boolean;
  readonly host: string;
  readonly port: string;
  readonly security: SmtpSecurity;
  readonly userName: string;
  readonly password: PasswordChoice;
  readonly senderName: string;
  readonly senderAddress: string;
  readonly publicBaseUrl: string;
  readonly runAt: string;
  readonly windows: readonly number[];
  readonly repeat: string;
}

type Part = Exclude<keyof ReminderForm, 'password'> | 'password';

/** Each setting: its part of the form, the name the API and the configuration use, and how the leave dialog lists it. */
const PARTS: readonly (Change & { readonly part: Part; readonly name: string; readonly config: string })[] = [
  { part: 'enabled', name: 'enabled', config: 'Reminders:Enabled', key: 'enabled', section: 'Sending', label: 'Send reminder emails' },
  { part: 'host', name: 'smtp.host', config: 'Reminders:Smtp:Host', key: 'host', section: 'Mail relay', label: 'Host' },
  { part: 'port', name: 'smtp.port', config: 'Reminders:Smtp:Port', key: 'port', section: 'Mail relay', label: 'Port' },
  { part: 'security', name: 'smtp.security', config: 'Reminders:Smtp:Security', key: 'security', section: 'Mail relay', label: 'Security' },
  { part: 'userName', name: 'smtp.userName', config: 'Reminders:Smtp:UserName', key: 'userName', section: 'Mail relay', label: 'User name' },
  { part: 'password', name: 'smtp.password', config: 'Reminders:Smtp:Password', key: 'password', section: 'Mail relay', label: 'Password' },
  { part: 'senderName', name: 'senderName', config: 'Reminders:SenderName', key: 'senderName', section: 'Sender and links', label: 'Sender name' },
  { part: 'senderAddress', name: 'senderAddress', config: 'Reminders:SenderAddress', key: 'senderAddress', section: 'Sender and links', label: 'Sender address' },
  { part: 'publicBaseUrl', name: 'publicBaseUrl', config: 'Reminders:PublicBaseUrl', key: 'publicBaseUrl', section: 'Sender and links', label: 'Public address of VITALS' },
  { part: 'runAt', name: 'runAt', config: 'Reminders:RunAt', key: 'runAt', section: 'When', label: 'Send each day at' },
  { part: 'windows', name: 'windows', config: 'Reminders:Windows', key: 'windows', section: 'When', label: 'Reminder windows' },
  { part: 'repeat', name: 'overdueRepeatDays', config: 'Reminders:OverdueRepeatDays', key: 'repeat', section: 'When', label: 'Overdue reviews' },
];

const SECURITIES: readonly { readonly value: SmtpSecurity; readonly label: string; readonly help: string }[] = [
  { value: 'none', label: 'None', help: 'Plain text. Only for a relay on the same network; usually port 25.' },
  { value: 'startTls', label: 'STARTTLS', help: 'Starts plain, then switches to encryption; usually port 587.' },
  { value: 'tls', label: 'TLS', help: 'Encrypted from the first byte; usually port 465.' },
];

function formOf(settings: ReminderSettings): ReminderForm {
  return {
    enabled: settings.enabled,
    host: settings.smtp.host ?? '',
    port: String(settings.smtp.port),
    security: settings.smtp.security,
    userName: settings.smtp.userName ?? '',
    password: { kind: 'keep' },
    senderName: settings.senderName,
    senderAddress: settings.senderAddress ?? '',
    publicBaseUrl: settings.publicBaseUrl ?? '',
    runAt: settings.runAt,
    windows: settings.windows,
    repeat: String(settings.overdueRepeatDays),
  };
}

function same(a: ReminderForm, b: ReminderForm, part: Part): boolean {
  if (part === 'windows') {
    return a.windows.join() === b.windows.join();
  }

  if (part === 'password') {
    const changes = (p: PasswordChoice) => p.kind === 'remove' || (p.kind === 'set' && p.value.length > 0);
    return !changes(a.password) && !changes(b.password);
  }

  return String(a[part]).trim() === String(b[part]).trim();
}

/**
 * The Reminder settings page (sub-project 5 spec 3 "5b"; the approved sample reminders-admin.html), for Administrators:
 * on or off, the mail relay (its password only ever "set" or not, with Change and Remove), the sender and the public
 * address, the run time, the windows and the overdue repeat, and Send a test email (to the Administrator's own address,
 * through the relay on the page, saved or not), with how reminders stand beside them. Settings the server's
 * configuration sets are read-only and say so. Saving sends every setting with the version read; unsaved changes are
 * protected as the Export theme page's are.
 */
@Component({
  selector: 'app-reminder-settings-page',
  imports: [Icon, LeaveDialog, ReminderStatus, ReminderWindows, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
  templateUrl: './reminder-settings-page.html',
  styles: `
    .spage { display: grid; grid-template-columns: minmax(0, var(--settings-form-w)) minmax(0, 1fr); gap: var(--s-6); align-items: start; }
    .sform { display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .sside { position: sticky; top: calc(var(--topbar-h) + var(--s-4)); display: flex; flex-direction: column; gap: var(--s-5); min-width: 0; }
    .cfg { display: inline-flex; align-items: center; gap: var(--s-1); padding: var(--s-0) var(--s-1); border: var(--line) solid var(--c-plate-edge); border-radius: var(--r-1); background: var(--c-panel); font: 600 var(--fs-2xs)/1 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; }
    .cfgkey { font: 400 var(--fs-mono-sm)/1.4 var(--f-mono); color: var(--c-steel); overflow-wrap: anywhere; }
    .is-cfg .input { background: var(--c-panel); border-style: dashed; }
    .fgrid--port { grid-template-columns: minmax(0, 1fr) var(--port-w); }
    .rplates { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: var(--s-2); }
    .rplate { position: relative; display: flex; flex-direction: column; gap: var(--s-0); padding: var(--s-2) var(--s-3); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); cursor: pointer; }
    .rplate input { position: absolute; opacity: 0; inset: 0; width: 100%; height: 100%; margin: 0; cursor: pointer; }
    .rplate b { display: flex; justify-content: space-between; gap: var(--s-2); font-size: var(--fs-md); font-weight: 600; }
    .rplate b::after { content: ''; width: var(--lamp); height: var(--lamp); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); align-self: center; }
    .rplate small { font-size: var(--fs-xs); color: var(--c-steel); line-height: 1.35; }
    .rplate:has(input:checked) { border-color: var(--c-link); box-shadow: inset 0 0 0 var(--line) var(--c-link); background: var(--c-link-soft); }
    .rplate:has(input:checked) b::after { background: var(--c-amber); border-color: var(--c-amber-line); }
    .rplate:has(input:focus-visible) { outline: var(--line-2) solid var(--c-focus); outline-offset: var(--s-0); }
    .rplate:has(input:disabled) { cursor: default; border-style: dashed; }
    .pwset { display: flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; min-height: var(--control-h); }
    .pw__state { display: inline-flex; align-items: center; gap: var(--s-2); height: var(--control-h); padding: 0 var(--s-3); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); }
    .pwset .input { flex: 1 1 10rem; }
    .input--time { max-width: var(--time-w); }
    .inline-num { display: inline-flex; align-items: center; gap: var(--s-2); flex-wrap: wrap; font-size: var(--fs-md); }
    .inline-num .input { width: var(--wadd-w); text-align: right; font-variant-numeric: tabular-nums; }
    .testres { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: var(--s-1) var(--s-3); padding: var(--s-3) var(--s-4); border: var(--line) solid var(--c-hairline-strong); border-left-width: var(--s-1); border-radius: var(--r-1); font-size: var(--fs-sm); }
    .testres strong { font-size: var(--fs-md); }
    .testres p + p { margin-top: var(--s-1); }
    .testres.is-ok { border-color: var(--c-go); background: var(--c-go-soft); }
    .testres.is-ok app-icon { color: var(--c-go); }
    .testres.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .testres.is-fail app-icon { color: var(--c-red); }
    .said { font: 400 var(--fs-mono-sm)/1.5 var(--f-mono); color: var(--c-ink); background: var(--c-raised); border: var(--line) solid var(--c-hairline); border-radius: var(--r-1); padding: var(--s-1) var(--s-2); overflow-wrap: anywhere; }
    @media (max-width: 1100px) { .spage { grid-template-columns: minmax(0, 1fr); } .sside { position: static; order: -1; } }
    @media (max-width: 700px) { .rplates { grid-template-columns: minmax(0, 1fr); } }
  `,
})
export class ReminderSettingsPage implements UnsavedWork {
  private readonly reminders = inject(RemindersService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly leaveDialog = viewChild(LeaveDialog);
  private readonly now = inject(CLOCK);

  protected readonly securities = SECURITIES;
  protected readonly saved = signal<ReminderSettings | null>(null);
  private readonly savedForm = computed(() => (this.saved() ? formOf(this.saved()!) : null));
  protected readonly form = signal<ReminderForm | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saveError = signal<string | null>(null);
  protected readonly savedNote = signal(false);
  protected readonly stale = signal(false);
  protected readonly saving = signal(false);
  protected readonly testing = signal(false);
  protected readonly test = signal<TestEmailResult | null>(null);
  protected readonly testedAt = signal('');
  protected readonly testError = signal<string | null>(null);
  protected readonly errors = signal<Readonly<Record<string, string>>>({});

  /** The settings the server's configuration sets, by their API name. */
  protected readonly configured = computed(() => new Set(this.saved()?.configured ?? []));
  protected readonly configuredCount = computed(() => this.configured().size);

  protected readonly changes = computed<readonly Change[]>(() => {
    const form = this.form();
    const savedForm = this.savedForm();
    return form && savedForm ? PARTS.filter(({ part }) => !same(form, savedForm, part)) : [];
  });
  protected readonly dirty = computed(() => this.changes().length > 0);

  constructor() {
    inject(DestroyRef).onDestroy(inject(UnsavedChanges).register(this));
    void this.load();
  }

  hasUnsavedChanges(): boolean {
    return this.dirty();
  }

  confirmLeave(): Promise<boolean> {
    return this.leaveDialog()?.ask('leave') ?? Promise.resolve(!this.hasUnsavedChanges());
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  async load(): Promise<void> {
    this.loadError.set(null);
    this.saveError.set(null);
    this.stale.set(false);
    try {
      this.adopt(await this.reminders.settings());
    } catch (error) {
      this.loadError.set(loadFailure(error));
      this.focusNotice();
    }
  }

  protected locked(name: string): boolean {
    return this.configured().has(name);
  }

  protected configKey(name: string): string {
    return PARTS.find((p) => p.name === name)?.config ?? name;
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  protected set<K extends keyof ReminderForm>(key: K, value: ReminderForm[K]): void {
    this.form.update((form) => (form ? { ...form, [key]: value } : form));
    const name = PARTS.find((p) => p.part === key)?.name ?? key;
    this.errors.update((errors) => ({ ...errors, [name]: '' }));
    this.savedNote.set(false);
  }

  protected toggle(): void {
    if (!this.locked('enabled')) {
      this.set('enabled', !this.form()!.enabled);
    }
  }

  protected changePassword(): void {
    this.set('password', { kind: 'set', value: '' });
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLInputElement>('#pw-new')?.focus(), { injector: this.injector });
  }

  protected discard(): void {
    const saved = this.saved();
    if (saved) {
      this.adopt(saved);
    }
  }

  /** The request the form makes: everything on the page, the password only when it changes. */
  private request(form: ReminderForm, version: number | null): ReminderSettingsRequest {
    const port = Number(form.port.trim());
    const repeat = Number(form.repeat.trim());
    return {
      enabled: form.enabled,
      smtp: {
        host: form.host.trim() || null,
        port: Number.isInteger(port) ? port : 0,
        security: form.security,
        userName: form.userName.trim() || null,
        password: form.password.kind === 'remove' ? '' : form.password.kind === 'set' && form.password.value ? form.password.value : null,
      },
      senderName: form.senderName.trim() || null,
      senderAddress: form.senderAddress.trim() || null,
      publicBaseUrl: form.publicBaseUrl.trim() || null,
      runAt: form.runAt || null,
      windows: [...form.windows],
      overdueRepeatDays: Number.isInteger(repeat) ? repeat : 0,
      expectedVersion: version,
    };
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const form = this.form();
    const saved = this.saved();
    if (this.saving() || !form || !saved) {
      return;
    }

    this.saving.set(true);
    this.saveError.set(null);
    this.savedNote.set(false);
    try {
      this.adopt(await this.reminders.saveSettings(this.request(form, saved.version)));
      this.savedNote.set(true);
      this.focusNotice();
    } catch (error) {
      this.refused(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async sendTest(): Promise<void> {
    const form = this.form();
    if (this.testing() || !form) {
      return;
    }

    this.testing.set(true);
    this.test.set(null);
    this.testError.set(null);
    try {
      const result = await this.reminders.testEmail(this.request(form, null));
      this.testedAt.set(clockTime(this.now().toISOString()));
      this.test.set(result);
    } catch (error) {
      const errors = validationErrors(error);
      this.testError.set(errors ? Object.values(errors).flat().join(' ') : actionFailure(error, 'send a test email'));
    } finally {
      this.testing.set(false);
    }
  }

  /** The API refused the save: its reasons go to their fields, and to the notice. */
  private refused(error: unknown): void {
    const errors = validationErrors(error);
    if (errors) {
      this.errors.set(Object.fromEntries(Object.entries(errors).map(([key, messages]) => [key.replace(/\[\d+\]$/, ''), messages[0] ?? ''])));
      this.saveError.set(Object.values(errors).flat().join(' '));
    } else {
      this.stale.set(error instanceof HttpErrorResponse && error.status === 409);
      this.saveError.set(actionFailure(error, 'change the reminder settings'));
    }

    this.focusNotice();
  }

  private adopt(settings: ReminderSettings): void {
    this.saved.set(settings);
    this.form.set(formOf(settings));
    this.errors.set({});
  }

  private focusNotice(): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('.notices h2')?.focus(), { injector: this.injector });
  }
}
~~~~

Create `client/src/app/settings/reminder-settings-page.html`:

~~~~html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow">Administration <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Reminder settings</h1>
      <p class="page-sub">The daily email about expiring certificates, secrets and dates, and overdue reviews. It goes only to system owners and internal support contacts, through the mail relay.</p>
    </div>
    <div class="actions"><a class="btn" routerLink="/settings/reminders/log"><app-icon name="log" />Reminders log</a></div>
  </div>

  <div class="notices">
    @if (loadError(); as error) {
      <section class="notice notice--sm notice--err" aria-labelledby="rn-read">
        <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not read</span></div>
        <div class="notice__txt">
          <h2 id="rn-read" tabindex="-1">The reminder settings couldn’t be read.</h2>
          <p>{{ error }}</p>
        </div>
        <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Try again</button></div>
      </section>
    }
    @if (savedNote()) {
      <section class="notice notice--sm notice--go" aria-labelledby="rn-saved">
        <div class="notice__k"><app-icon name="check" /><span class="notice__small">Saved</span></div>
        <div class="notice__txt">
          <h2 id="rn-saved" tabindex="-1">Reminder settings saved.</h2>
          <p>{{ saved()?.enabled ? 'The next run uses them.' : 'Reminders stay off until you turn them on.' }}</p>
        </div>
      </section>
    }
    @if (saveError(); as error) {
      <section class="notice notice--sm notice--err" aria-labelledby="rn-unsaved">
        <div class="notice__k"><app-icon name="alert" /><span class="notice__small">Not saved</span></div>
        <div class="notice__txt">
          <h2 id="rn-unsaved" tabindex="-1">The settings weren’t saved.</h2>
          <p>{{ error }}</p>
        </div>
        @if (stale()) {
          <div class="notice__act"><button class="btn btn--sm" type="button" (click)="load()"><app-icon name="retry" size="xs" />Load the saved settings</button></div>
        }
      </section>
    }
    @if (configuredCount() > 0) {
      <section class="notice notice--new" aria-labelledby="rn-config">
        <div class="notice__k"><span class="notice__slot" aria-hidden="true"><app-icon name="lock" size="md" /></span><span class="notice__small">Config</span></div>
        <div class="notice__txt">
          <h2 id="rn-config">Some settings come from the server’s configuration</h2>
          <p>
            Values under <code>Reminders</code> in appsettings.json or environment variables win over this page, so the
            {{ configuredCount() === 1 ? 'one' : configuredCount() }} marked below {{ configuredCount() === 1 ? 'is' : 'are' }} read-only here. Change them where the server is
            configured, then restart VITALS. The rest you can still change and save.
          </p>
          @for (problem of saved()?.configurationProblems ?? []; track problem) {
            <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ problem }}</span></p>
          }
        </div>
      </section>
    }
  </div>

  @if (form(); as f) {
    <div class="spage">
      <form class="sform" novalidate (submit)="save($event)">
        <section class="fset" aria-labelledby="s1">
          <div class="fset__head"><span class="rsec__no">01</span><h2 class="rsec__title" id="s1">Sending</h2></div>
          <div class="fset__body">
            <div class="field" [class.is-cfg]="locked('enabled')">
              <button class="switch" type="button" role="switch" id="on-sw" [attr.aria-checked]="f.enabled" [attr.aria-disabled]="locked('enabled') ? 'true' : null" aria-describedby="on-help" (click)="toggle()">
                <span class="switch__track" aria-hidden="true"></span>Send reminder emails
              </button>
              @if (locked('enabled')) {
                <span class="cfgkey">{{ configKey('enabled') }}</span>
              }
              <p class="help" id="on-help">Off when VITALS is installed. Turn it on once a test email arrives. The dashboard shows the same items either way.</p>
              @if (errors()['enabled']; as message) {
                <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
            </div>
          </div>
        </section>

        <section class="fset" aria-labelledby="s2">
          <div class="fset__head">
            <span class="rsec__no">02</span><h2 class="rsec__title" id="s2">Mail relay</h2>
            <span class="fset__desc">The SMTP server VITALS hands its email to. Usually an internal relay that accepts mail from application servers.</span>
          </div>
          <div class="fset__body">
            <div class="fgrid fgrid--port">
              <div class="field" [class.is-cfg]="locked('smtp.host')">
                <label class="flabel" for="host">Host <span class="req" aria-hidden="true">*</span>@if (locked('smtp.host')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--sm mono" id="host" spellcheck="false" autocomplete="off" [value]="f.host" [readOnly]="locked('smtp.host')" (input)="set('host', value($event))" [attr.aria-invalid]="errors()['smtp.host'] ? 'true' : null" aria-describedby="host-err" />
                @if (locked('smtp.host')) {
                  <span class="cfgkey">{{ configKey('smtp.host') }}</span>
                }
                @if (errors()['smtp.host']; as message) {
                  <p class="ferror" id="host-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
              <div class="field" [class.is-cfg]="locked('smtp.port')">
                <label class="flabel" for="port">Port <span class="req" aria-hidden="true">*</span>@if (locked('smtp.port')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--sm mono" id="port" inputmode="numeric" [value]="f.port" [readOnly]="locked('smtp.port')" (input)="set('port', value($event))" [attr.aria-invalid]="errors()['smtp.port'] ? 'true' : null" aria-describedby="port-err" />
                @if (errors()['smtp.port']; as message) {
                  <p class="ferror" id="port-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
            </div>
            <fieldset class="field" [class.is-cfg]="locked('smtp.security')">
              <legend class="flabel">Security@if (locked('smtp.security')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</legend>
              <div class="rplates">
                @for (option of securities; track option.value) {
                  <label class="rplate">
                    <input type="radio" name="security" [value]="option.value" [checked]="f.security === option.value" [disabled]="locked('smtp.security')" (change)="set('security', option.value)" />
                    <b>{{ option.label }}</b><small>{{ option.help }}</small>
                  </label>
                }
              </div>
              @if (errors()['smtp.security']; as message) {
                <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
            </fieldset>
            <div class="fgrid">
              <div class="field" [class.is-cfg]="locked('smtp.userName')">
                <label class="flabel" for="user">User name <small>Optional</small>@if (locked('smtp.userName')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--sm mono" id="user" spellcheck="false" autocomplete="off" [value]="f.userName" [readOnly]="locked('smtp.userName')" (input)="set('userName', value($event))" aria-describedby="user-help user-err" [attr.aria-invalid]="errors()['smtp.userName'] ? 'true' : null" />
                <p class="help" id="user-help">Leave empty if the relay accepts mail from this server without signing in. Signing in needs STARTTLS or TLS.</p>
                @if (errors()['smtp.userName']; as message) {
                  <p class="ferror" id="user-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
              <div class="field" [class.is-cfg]="locked('smtp.password')">
                <span class="flabel" id="pw-k">Password <small>Optional</small>@if (locked('smtp.password')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</span>
                <div class="pwset" role="group" aria-labelledby="pw-k">
                  @if (locked('smtp.password')) {
                    <span class="pw__state"><app-icon name="lock" size="xs" />Password set</span>
                  } @else if (f.password.kind === 'set' || (f.password.kind === 'keep' && !saved()?.smtp?.passwordSet)) {
                    <input class="input input--sm mono" id="pw-new" type="password" autocomplete="new-password" aria-labelledby="pw-k" aria-describedby="pw-help pw-err" [value]="f.password.kind === 'set' ? f.password.value : ''" (input)="set('password', { kind: 'set', value: value($event) })" />
                    @if (saved()?.smtp?.passwordSet) {
                      <button class="btn btn--sm btn--quiet" type="button" (click)="set('password', { kind: 'keep' })">Keep the saved one</button>
                    }
                  } @else if (f.password.kind === 'remove') {
                    <span class="pw__state is-none">Removed when you save</span>
                    <button class="btn btn--sm btn--quiet" type="button" (click)="set('password', { kind: 'keep' })">Undo</button>
                  } @else {
                    <span class="pw__state"><app-icon name="lock" size="xs" />Password set</span>
                    <button class="btn btn--sm" type="button" (click)="changePassword()">Change</button>
                    <button class="btn btn--sm btn--quiet" type="button" (click)="set('password', { kind: 'remove' })">Remove</button>
                  }
                </div>
                <p class="help" id="pw-help">Stored encrypted. VITALS never shows it again, and the audit log records only that it changed.</p>
                @if (errors()['smtp.password']; as message) {
                  <p class="ferror" id="pw-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
            </div>
          </div>
        </section>

        <section class="fset" aria-labelledby="s3">
          <div class="fset__head"><span class="rsec__no">03</span><h2 class="rsec__title" id="s3">Sender and links</h2></div>
          <div class="fset__body">
            <div class="fgrid">
              <div class="field" [class.is-cfg]="locked('senderName')">
                <label class="flabel" for="fname">Sender name <span class="req" aria-hidden="true">*</span>@if (locked('senderName')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--sm" id="fname" [value]="f.senderName" [readOnly]="locked('senderName')" (input)="set('senderName', value($event))" [attr.aria-invalid]="errors()['senderName'] ? 'true' : null" aria-describedby="fname-err" />
                @if (errors()['senderName']; as message) {
                  <p class="ferror" id="fname-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
              <div class="field" [class.is-cfg]="locked('senderAddress')">
                <label class="flabel" for="faddr">Sender address <span class="req" aria-hidden="true">*</span>@if (locked('senderAddress')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--sm mono" id="faddr" spellcheck="false" [value]="f.senderAddress" [readOnly]="locked('senderAddress')" (input)="set('senderAddress', value($event))" aria-describedby="faddr-help faddr-err" [attr.aria-invalid]="errors()['senderAddress'] ? 'true' : null" />
                <p class="help" id="faddr-help">Replies go here, so use a mailbox someone reads.</p>
                @if (errors()['senderAddress']; as message) {
                  <p class="ferror" id="faddr-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
              <div class="field span-2" [class.is-cfg]="locked('publicBaseUrl')">
                <label class="flabel" for="base">Public address of VITALS <span class="req" aria-hidden="true">*</span>@if (locked('publicBaseUrl')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
                <input class="input input--sm mono" id="base" spellcheck="false" [value]="f.publicBaseUrl" [readOnly]="locked('publicBaseUrl')" (input)="set('publicBaseUrl', value($event))" aria-describedby="base-help base-err" [attr.aria-invalid]="errors()['publicBaseUrl'] ? 'true' : null" />
                @if (locked('publicBaseUrl')) {
                  <span class="cfgkey">{{ configKey('publicBaseUrl') }}</span>
                }
                <p class="help" id="base-help">The address people type to reach VITALS. Every link in an email starts with it. Needed before reminders can be turned on.</p>
                @if (errors()['publicBaseUrl']; as message) {
                  <p class="ferror" id="base-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </div>
            </div>
          </div>
        </section>

        <section class="fset" aria-labelledby="s4">
          <div class="fset__head"><span class="rsec__no">04</span><h2 class="rsec__title" id="s4">When</h2></div>
          <div class="fset__body">
            <div class="field" [class.is-cfg]="locked('runAt')">
              <label class="flabel" for="runat">Send each day at@if (locked('runAt')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
              <input class="input input--sm mono input--time" id="runat" type="time" [value]="f.runAt" [readOnly]="locked('runAt')" (input)="set('runAt', value($event))" aria-describedby="runat-help runat-err" [attr.aria-invalid]="errors()['runAt'] ? 'true' : null" />
              <p class="help" id="runat-help">The server’s time ({{ saved()?.timeZone }}). One server sends. If every server was down at that time, the run happens when one starts, and never twice in a day.</p>
              @if (errors()['runAt']; as message) {
                <p class="ferror" id="runat-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
            </div>
            <fieldset class="field" [class.is-cfg]="locked('windows')" aria-describedby="win-help">
              <legend class="flabel">Remind this many days before a date@if (locked('windows')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</legend>
              <app-reminder-windows [windows]="f.windows" [locked]="locked('windows')" (windowsChange)="set('windows', $event)">
                <p class="help" id="win-help">Each certificate, secret and watched date gets one reminder per window, plus one on the day it passes. Acknowledging quiets it until the next.</p>
                @if (errors()['windows']; as message) {
                  <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
                }
              </app-reminder-windows>
            </fieldset>
            <div class="field" [class.is-cfg]="locked('overdueRepeatDays')">
              <label class="flabel" for="rep">Overdue reviews@if (locked('overdueRepeatDays')) { <span class="cfg"><app-icon name="lock" size="xs" />Config</span> }</label>
              <span class="inline-num">
                Remind when a record passes its review date, then every
                <input class="input input--sm mono" id="rep" inputmode="numeric" [value]="f.repeat" [readOnly]="locked('overdueRepeatDays')" (input)="set('repeat', value($event))" aria-describedby="rep-help rep-err" [attr.aria-invalid]="errors()['overdueRepeatDays'] ? 'true' : null" />
                days until it’s reviewed.
              </span>
              <p class="help" id="rep-help">From 1 to 90 days.</p>
              @if (errors()['overdueRepeatDays']; as message) {
                <p class="ferror" id="rep-err"><app-icon name="alert" size="xs" /><span>{{ message }}</span></p>
              }
            </div>
          </div>
        </section>

        <section class="fset" aria-labelledby="s5">
          <div class="fset__head"><span class="rsec__no">05</span><h2 class="rsec__title" id="s5">Test</h2></div>
          <div class="fset__body">
            <div class="field">
              <div class="actions">
                <button class="btn" type="button" aria-describedby="test-help" [attr.aria-disabled]="testing() || !saved()?.yourEmail ? 'true' : null" (click)="saved()?.yourEmail && sendTest()">
                  @if (testing()) {
                    <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Sending…
                  } @else {
                    <app-icon name="send" />Send a test email
                  }
                </button>
              </div>
              @if (saved()?.yourEmail; as email) {
                <p class="help" id="test-help">Sends a short message to <b>{{ email }}</b>, your account’s address, through the relay above. It uses what’s on this page, saved or not.</p>
              } @else {
                <p class="help" id="test-help">Your account has no email address, so there is nowhere to send a test. An Administrator can add one with the users API.</p>
              }
            </div>
            <div role="status" aria-live="polite">
              @if (test(); as result) {
                @if (result.delivered) {
                  <div class="testres is-ok">
                    <app-icon name="check" />
                    <div>
                      <p><strong>Test email sent to {{ result.to }} at {{ testedAt() }}</strong></p>
                      <p>The relay accepted it. If it isn’t in your inbox in a few minutes, check your junk folder, then ask whoever runs the relay to look for it in its log.</p>
                    </div>
                  </div>
                } @else {
                  <div class="testres is-fail">
                    <app-icon name="alert" />
                    <div>
                      <p><strong>{{ result.problem?.title }}</strong></p>
                      <p>{{ result.problem?.advice }}</p>
                      <p class="said">{{ result.problem?.technical }}</p>
                    </div>
                  </div>
                }
              }
              @if (testError(); as error) {
                <p class="ferror"><app-icon name="alert" size="xs" /><span>{{ error }}</span></p>
              }
            </div>
          </div>
        </section>

        <div class="savebar">
          <div class="savebar__status" role="status">
            @if (dirty()) {
              <span class="dirty">Unsaved changes</span>
            } @else {
              <span class="clean">No unsaved changes</span>
            }
          </div>
          <div class="actions">
            <button class="btn" type="button" [disabled]="!dirty() || saving()" (click)="discard()">Discard changes</button>
            <button class="btn btn--primary" type="submit" [attr.aria-disabled]="saving() ? 'true' : null">
              @if (saving()) {
                <span class="spin" aria-hidden="true"><i></i><i></i><i></i></span>Saving…
              } @else {
                <app-icon name="check" />Save settings
              }
            </button>
          </div>
        </div>
      </form>

      <aside class="sside" aria-label="Reminder status">
        <app-reminder-status [settings]="saved()!" />
      </aside>
    </div>
  }
  <app-leave-dialog name="the reminder settings" [changes]="changes()" />
</section>
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
        canActivate: [adminGuard],
~~~~

with:

~~~~ts
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      {
        path: 'settings/reminders',
        loadComponent: () => import('./settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
        canActivate: [adminGuard],
        canDeactivate: [unsavedChangesGuard],
        title: 'Reminder settings',
      },
      {
        path: 'settings/export-theme',
        loadComponent: () => import('./settings/export-theme-page').then((m) => m.ExportThemePage),
        canActivate: [adminGuard],
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
 * The signed-in frame: the rail with the main screens, the top bar with the search box (sub-project 4 spec 4b) and the
 * user, and the current screen. An
 * Administrator's name is an account menu (sub-project 3 spec 7a, the approved sample export-theme.html) holding the
 * Export theme page and Sign out, until the admin area exists; everyone else has a Sign out button.
 */
@Component({
  selector: 'app-shell',
~~~~

with:

~~~~ts
 * The signed-in frame: the rail with the main screens, the top bar with the search box (sub-project 4 spec 4b) and the
 * user, and the current screen. An
 * Administrator's name is an account menu (sub-project 3 spec 7a, the approved sample export-theme.html) holding the
 * Export theme page, the Reminder settings and Reminders log pages (sub-project 5b) and Sign out, until the admin area
 * exists; everyone else has a Sign out button.
 */
@Component({
  selector: 'app-shell',
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
                  <div class="umenu" id="account-menu" role="menu" tabindex="-1" aria-labelledby="account-button" (keydown)="menuKey($event)">
                    <div role="group" aria-label="Administration">
                      <p class="umenu__k" aria-hidden="true">Administration</p>
                      <a role="menuitem" routerLink="/settings/export-theme" tabindex="-1" [attr.aria-current]="onThemePage() ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><circle cx="7.5" cy="11" r="1.2"/><circle cx="10" cy="7" r="1.2"/><circle cx="15" cy="7.5" r="1.2"/></svg>
                        Export theme
                      </a>
                    </div>
                    <hr role="separator">
~~~~

with:

~~~~ts
                  <div class="umenu" id="account-menu" role="menu" tabindex="-1" aria-labelledby="account-button" (keydown)="menuKey($event)">
                    <div role="group" aria-label="Administration">
                      <p class="umenu__k" aria-hidden="true">Administration</p>
                      <a role="menuitem" routerLink="/settings/export-theme" tabindex="-1" [attr.aria-current]="onPage('/settings/export-theme') ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M12 3a9 9 0 1 0 0 18c1.2 0 1.8-.8 1.8-1.7 0-1.3-1-1.6-1-2.6 0-.8.6-1.4 1.5-1.4H17a4 4 0 0 0 4-4c0-4.6-4-8.3-9-8.3z"/><circle cx="7.5" cy="11" r="1.2"/><circle cx="10" cy="7" r="1.2"/><circle cx="15" cy="7.5" r="1.2"/></svg>
                        Export theme
                      </a>
                      <a role="menuitem" routerLink="/settings/reminders" tabindex="-1" [attr.aria-current]="onPage('/settings/reminders') ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z"/><path d="M10 20.5a2 2 0 0 0 4 0"/></svg>
                        Reminder settings
                      </a>
                      <a role="menuitem" routerLink="/settings/reminders/log" tabindex="-1" [attr.aria-current]="onPage('/settings/reminders/log') ? 'page' : null" (click)="closeMenu(false)">
                        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><path d="M6 3h9l4 4v14H6z"/><path d="M9 11h7M9 14.5h7M9 18h4"/></svg>
                        Reminders log
                      </a>
                    </div>
                    <hr role="separator">
~~~~

In `client/src/app/shell/shell.ts`, replace:

~~~~ts
  protected readonly isAdmin = computed(() => this.auth.user()?.roles.includes('Administrator') ?? false);

  private readonly url = signal(this.router.url);
  protected readonly onThemePage = computed(() => pathOf(this.url()) === '/settings/export-theme');
  protected readonly onSearchPage = computed(() => pathOf(this.url()) === '/search');

  constructor() {
~~~~

with:

~~~~ts
  protected readonly isAdmin = computed(() => this.auth.user()?.roles.includes('Administrator') ?? false);

  private readonly url = signal(this.router.url);
  /** Whether the current screen is this page (the account menu marks it). */
  protected onPage(path: string): boolean {
    return pathOf(this.url()) === path;
  }
  protected readonly onSearchPage = computed(() => pathOf(this.url()) === '/search');

  constructor() {
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  808 passed (808)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/app.routes.ts client/src/app/settings/reminder-settings-page.html client/src/app/settings/reminder-settings-page.ts client/src/app/settings/reminder-status.ts client/src/app/settings/reminder-windows.ts client/src/app/shell/shell.ts
git add client/src/app/settings/reminder-settings-page.spec.ts client/src/app/shell/shell.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Reminder settings page and the account menu's Reminders entries

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 14: The Reminders log page

Decision 109 (spec 5 section 3 "the Reminders log page"; the approved sample `reminders-admin.html`, states Last 7 days, Not delivered, Relay down and Filtered to nothing). `/settings/reminders/log` (Administrators, loaded when first opened) is a register: Record, Recipient or person (both settle before asking), State and Date, chips for the filters in use with Clear all, how many entries, and Show (remembered, `pageSizes["reminders.log"]`). Entries are grouped by the reader's day, each day with what its run did (`reminder-log-view.ts`): a digest (to whom, delivered, will retry and when, with how to fix a refused address, gave up, withdrawn or unconfirmed), an acknowledgement (who, the note, quiet until when) or a closing (why, who). When the last run couldn't reach the relay, a notice says so first, with Test the relay. The filters can come in the address (`?state=notDelivered`, as the settings page links).

**Files:**
- Create: `client/src/app/settings/reminder-log-view.ts`, `client/src/app/settings/reminders-log-page.html`, `client/src/app/settings/reminders-log-page.ts`
- Modify: `client/src/app/app.routes.ts`, `client/src/app/preferences/preferences.service.ts`
- Test: `client/src/app/reminders/testing.ts`, `client/src/app/settings/reminder-log-view.spec.ts`, `client/src/app/settings/reminders-log-page.spec.ts`

- [ ] **Step 1: Write the failing tests**

In `client/src/app/reminders/testing.ts`, replace:

~~~~ts
import type { RecordReminders, Reminder, ReminderDelivery, ReminderEvent, ReminderSettings } from '../api/types';

/** Harbor HR's reminders as the 5 samples show them, on Saturday, October 3, 2026. */
export const TODAY = '2026-10-03';
export const NOW = new Date('2026-10-03T14:30:00Z');
export const HARBOR = 'b1000000-0000-7000-8000-000000000001';
~~~~

with:

~~~~ts
import type { RecordReminders, Reminder, ReminderDelivery, ReminderEvent, ReminderLogEntry, ReminderLogItem, ReminderRun, ReminderSettings } from '../api/types';

/** Harbor HR's reminders as the 5 samples show them, on Saturday, October 3, 2026. */
export const TODAY = '2026-10-03';
export const NOW = new Date('2026-10-03T14:30:00Z');
export const HARBOR = 'b1000000-0000-7000-8000-000000000001';
~~~~

In `client/src/app/reminders/testing.ts`, replace:

~~~~ts
    },
    version: 3,
    ...overrides,
  };
}
~~~~

with:

~~~~ts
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
~~~~

Create `client/src/app/settings/reminder-log-view.spec.ts`:

~~~~ts
import { clockTime } from '../reminders/reminder-view';
import { NOW, digestEntry, logItem, run } from '../reminders/testing';
import { localDay, logDays, logRow, runWords } from './reminder-log-view';

const FLEETWISE = logItem({ recordKind: 'system', recordId: 'b2000000-0000-7000-8000-000000000001', recordName: 'Fleetwise Maintenance', systemId: 'b2000000-0000-7000-8000-000000000001', systemName: 'Fleetwise Maintenance', subject: 'review', kind: null, name: 'Review', dueOn: '2026-09-15', window: null, ordinal: 3 });

describe('the Reminders log’s lines', () => {
  it('says what a day’s run did', () => {
    const at = clockTime('2026-10-03T12:00:00Z');
    expect(runWords(run())).toBe(`Run at ${at} on vitals-app-02 · 3 digests · 1 not delivered`);
    expect(runWords(run({ digests: 0, failed: 0, retried: 1 }))).toBe(`Run at ${at} on vitals-app-02 · nothing new was due · 1 retry`);
    expect(runWords(run({ digests: 1, failed: 0, retried: 2 }))).toBe(`Run at ${at} on vitals-app-02 · 1 digest · 2 retries`);
    expect(runWords(run({ failed: 4, problem: 'Couldn’t reach smtp-relay on port 587: Connection timed out' }))).toBe(`Run at ${at} on vitals-app-02 · couldn’t reach the relay · 4 digests waiting`);
    expect(runWords(run({ state: 'running', finishedAt: null }))).toBe(`Run at ${at} on vitals-app-02 · still running`);
    expect(runWords(run({ state: 'failed', problem: 'The database was busy.' }))).toBe(`Run at ${at} on vitals-app-02 · stopped: The database was busy.`);
  });

  it('shows a delivered digest about one reminder, under its record, with its window', () => {
    const row = logRow(digestEntry('hris@riverton.example'), 0, '2026-10-04T12:00:00Z', NOW);
    expect(row).toMatchObject({
      event: 'Digest sent',
      tone: '',
      title: 'Harbor HR › Payroll export feed',
      link: ['/components', 'e1000000-0000-7000-8000-000000000001'],
      items: [],
      sub: 'svc_harbor_sftp · Secret · 30 days',
      email: 'hris@riverton.example',
      tag: { label: 'Delivered', tone: 'go' },
      small: null,
    });
    expect(logRow(digestEntry('hris@riverton.example', { attempts: 2 }), 0, null, NOW).small).toBe('On the 2nd try.');
  });

  it('shows a digest about several records by their systems, its reminders listed', () => {
    const row = logRow(digestEntry('marcus.lee@riverton.example', { items: [logItem(), FLEETWISE] }), 0, null, NOW);
    expect(row.title).toBe('Harbor HR and Fleetwise Maintenance');
    expect(row.link).toBeNull();
    expect(row.items.map((i) => `${i.record} · ${i.what}`)).toEqual(['Harbor HR › Payroll export feed · svc_harbor_sftp · Secret · 30 days', 'Fleetwise Maintenance · Review overdue (3rd reminder)']);
    expect(row.sub).toBeNull();
  });

  it('says when a digest that wasn’t delivered is tried again, and how to fix a refused address', () => {
    const refused = logRow(
      digestEntry('fleet@riverton.example', { items: [FLEETWISE], deliveryState: 'failed', attempts: 2, willRetry: true, problem: 'The relay refused fleet@riverton.example: 550 5.1.1 no such mailbox' }),
      0,
      '2026-10-04T12:00:00Z',
      NOW,
    );
    expect(refused).toMatchObject({
      event: 'Not delivered',
      tone: 'fail',
      sub: 'Review overdue (3rd reminder)',
      error: 'The relay refused fleet@riverton.example: 550 5.1.1 no such mailbox Tried 2 times.',
      tag: { label: 'Will retry', tone: 'crit' },
    });
    expect(refused.small).toMatch(/^Next try Sun Oct 4 at \d\d:\d\d\. If the address is wrong, fix Fleetwise Maintenance’s contacts\.$/);

    const held = logRow(digestEntry('apps@riverton.example', { deliveryState: 'pending', willRetry: true, problem: 'Couldn’t reach smtp-relay on port 587: Connection timed out' }), 0, null, NOW);
    expect(held).toMatchObject({ event: 'Not delivered', error: 'Couldn’t reach smtp-relay on port 587: Connection timed out', small: 'Tried again when reminders are on.' });

    const gaveUp = logRow(digestEntry('fleet@riverton.example', { deliveryState: 'gaveUp', attempts: 3, problem: 'The relay refused fleet@riverton.example: 550' }), 0, null, NOW);
    expect(gaveUp).toMatchObject({ event: 'Not delivered', tag: { label: 'Gave up', tone: 'crit' }, small: 'Not tried again.', error: 'The relay refused fleet@riverton.example: 550 Tried 3 times.' });
  });

  it('shows withdrawn, unconfirmed and waiting digests as they stand', () => {
    expect(logRow(digestEntry('a@riverton.example', { deliveryState: 'withdrawn', problem: 'Everything in it was handled first.' }), 0, null, NOW)).toMatchObject({ event: 'Not sent', text: 'Everything in it was handled first.', tag: { label: 'Withdrawn', tone: 'quiet' } });
    expect(logRow(digestEntry('a@riverton.example', { deliveryState: 'unconfirmed', problem: 'The server sending it stopped.' }), 0, null, NOW)).toMatchObject({ event: 'Digest sent', tag: { label: 'Unconfirmed', tone: 'quiet' } });
    expect(logRow(digestEntry('a@riverton.example', { deliveryState: 'pending' }), 0, null, NOW)).toMatchObject({ tag: { label: 'Waiting', tone: 'quiet' }, small: 'Goes at the next run.' });
  });

  it('shows an acknowledgement with who, the note, and until when it is quiet', () => {
    const cert = logItem({ recordName: 'Management console', systemName: 'Keystone Access', kind: 'certificate', name: 'keystone-mgmt.corp.riverton.example', dueOn: '2026-10-09', window: 7 });
    const row = logRow({ ...digestEntry(''), kind: 'acknowledged', email: null, deliveryState: null, items: [cert], by: 'Ana Okafor', note: 'New certificate requested.', quietUntil: '2026-10-09' }, 0, null, NOW);
    expect(row).toMatchObject({ event: 'Acknowledged', tone: 'ack', title: 'Keystone Access › Management console', sub: 'keystone-mgmt.corp.riverton.example', mono: true, note: 'New certificate requested.', person: 'Ana Okafor', tag: { label: 'Quiet', tone: 'ack' }, small: 'Quiet until it expires on Oct 9' });
    expect(logRow({ ...digestEntry(''), kind: 'acknowledged', items: [cert], by: 'Ana Okafor', note: 'x', quietUntil: '2026-10-02' }, 0, null, NOW).small).toBe('Quiet until Oct 2');
  });

  it('shows a closed reminder with why, and who closed it', () => {
    const secret = logItem({ recordKind: 'system', recordName: 'Courtroom Recording', systemName: 'Courtroom Recording', name: 'svc_courtroom_sync', dueOn: '2026-10-20' });
    const renewed = logRow({ ...digestEntry(''), kind: 'closed', email: null, deliveryState: null, items: [secret], by: 'Ana Okafor', reason: 'renewed', changedTo: '2027-10-20' }, 0, null, NOW);
    expect(renewed).toMatchObject({ event: 'Closed', tone: 'closed', sub: 'svc_courtroom_sync · Secret', text: 'Renewed: its expiry date changed from Oct 20, 2026 to Oct 20, 2027.', person: 'Ana Okafor', tag: { label: 'Closed', tone: 'quiet' } });
    expect(logRow({ ...digestEntry(''), kind: 'closed', items: [secret], by: null, reason: 'archived' }, 0, null, NOW)).toMatchObject({ text: 'The record was archived.', person: 'VITALS' });
  });

  it('puts the lines under the reader’s days, each with its run', () => {
    const days = logDays(
      [digestEntry('a@riverton.example'), digestEntry('b@riverton.example'), digestEntry('c@riverton.example', { at: '2026-10-01T12:00:02Z' })],
      [run(), run({ day: '2026-10-01', startedAt: '2026-10-01T12:00:00Z', digests: 6, failed: 0 })],
      null,
      NOW,
    );
    expect(days.map((d) => [d.day, d.heading, d.rows.length])).toEqual([
      [localDay('2026-10-03T12:00:02Z'), 'Saturday, October 3', 2],
      [localDay('2026-10-01T12:00:02Z'), 'Thursday, October 1', 1],
    ]);
    expect(days[1]!.run).toContain('6 digests');
    expect(logDays([digestEntry('a@riverton.example', { at: '2026-09-29T15:12:00Z' })], [], null, NOW)[0]!.run).toBeNull();
  });
});
~~~~

Create `client/src/app/settings/reminders-log-page.spec.ts`:

~~~~ts
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, type TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import type { ReminderLogEntry, ReminderSettings } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { NOW, digestEntry, reminderSettings, run } from '../reminders/testing';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS } from '../shared/debounced';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { RemindersLogPage } from './reminders-log-page';

const LOG = '/api/v1/reminders';
const SETTINGS = '/api/v1/settings/reminders';

describe('the Reminders log page', () => {
  let http: HttpTestingController;
  const setPageSize = vi.fn();
  const show = vi.fn();

  function render(params: Record<string, string> = {}, settings: ReminderSettings = reminderSettings()) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(params) } } },
        { provide: CLOCK, useValue: () => NOW },
        { provide: PreferencesService, useValue: { pageSize: () => 25, setPageSize } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(RemindersLogPage);
    TestBed.tick();
    http.expectOne(SETTINGS).flush(settings);
    return fixture;
  }

  function request(): TestRequest {
    return http.expectOne((r) => r.url === LOG);
  }

  async function answer(fixture: ReturnType<typeof render>, entries: ReminderLogEntry[], total = entries.length): Promise<HTMLElement> {
    request().flush({ entries, total, page: 1, pageSize: 25, runs: [run()] });
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  /** The text as it reads, the screen-reader words included. */
  function text(element: Element | null): string {
    return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, FILTER_DELAY_MS + 30));
    TestBed.tick();
  }

  beforeEach(() => {
    setPageSize.mockClear();
    show.mockClear();
  });

  afterEach(() => http.verify());

  it('lists the last 7 days by day, each with its run, newest first', async () => {
    const fixture = render();
    const asked = request();
    expect(asked.request.params.keys().sort()).toEqual(['days', 'page', 'pageSize']);
    expect([asked.request.params.get('days'), asked.request.params.get('page'), asked.request.params.get('pageSize')]).toEqual(['7', '1', '25']);
    asked.flush({ entries: [digestEntry('hris@riverton.example'), digestEntry('fleet@riverton.example', { deliveryState: 'failed', attempts: 2, problem: 'The relay refused fleet@riverton.example: 550 5.1.1' })], total: 2, page: 1, pageSize: 25, runs: [run()] });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(words(page.querySelector('.reg__status [role="status"]'))).toBe('2 entries · last 7 days');
    expect(words(page.querySelector('.reg__strip'))).toBe('VITALS · Reminders log Daily run 07:00 Central Standard Time');
    expect(words(page.querySelector('.grp'))).toMatch(/^Saturday, October 3 Run at \d\d:\d\d on vitals-app-02 · 3 digests · 1 not delivered$/);
    const rows = [...page.querySelectorAll('tbody tr:not(.grp)')];
    expect(rows.map((r) => words(r.querySelector('.col-ev')))).toEqual(['Digest sent', 'Not delivered']);
    expect(words(rows[0]!.querySelector('[data-label="Record"]'))).toBe('Harbor HR › Payroll export feed svc_harbor_sftp · Secret · 30 days');
    expect(rows[0]!.querySelector('a')!.getAttribute('href')).toBe('/components/e1000000-0000-7000-8000-000000000001#sec-panel-reminders');
    expect(text(rows[1]!.querySelector('.addr-chip'))).toBe('fleet@riverton.example');
    expect(rows[1]!.querySelector('.addr-chip')!.classList).toContain('is-fail');
    expect(words(rows[1]!.querySelector('.col-state .stag'))).toBe('Will retry');
    expect(page.querySelector('.notice')).toBeNull();
  });

  it('starts from the filters in the address, and narrows by record, person and state as they are chosen', async () => {
    const fixture = render({ state: 'notDelivered', days: '30' });
    const first = request();
    expect([first.request.params.get('state'), first.request.params.get('days')]).toEqual(['notDelivered', '30']);
    first.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector<HTMLSelectElement>('#f-state')!.value).toBe('notDelivered');
    expect([...page.querySelectorAll('.chips button')].map(text)).toEqual(['State: Not delivered, remove', 'Clear all']);

    const record = page.querySelector<HTMLInputElement>('#f-rec')!;
    record.value = 'harbor';
    record.dispatchEvent(new Event('input'));
    const person = page.querySelector<HTMLInputElement>('#f-to')!;
    person.value = ' dana ';
    person.dispatchEvent(new Event('input'));
    await settle();
    const narrowed = request();
    expect([narrowed.request.params.get('record'), narrowed.request.params.get('person'), narrowed.request.params.get('page')]).toEqual(['harbor', 'dana', '1']);
    narrowed.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();

    expect([...page.querySelectorAll('.chips button')].map(text)).toEqual(['Record: harbor, remove', 'Recipient: dana, remove', 'State: Not delivered, remove', 'Clear all']);
    expect(words(page.querySelector('.regmsg'))).toBe('0 No entries match Nothing in the last 30 days matches these filters. Try a longer date range, or clear a filter. Clear filters');

    [...page.querySelectorAll<HTMLButtonElement>('.regmsg button')].find((b) => words(b) === 'Clear filters')!.click();
    await settle();
    expect(document.activeElement).toBe(record);
    // The state clears at once, the typed filters once they settle: the first request gives way to the second.
    const asked = http.match((r) => r.url === LOG);
    expect(asked.slice(0, -1).every((r) => r.cancelled)).toBe(true);
    const cleared = asked.at(-1)!;
    expect(cleared.request.params.has('record') || cleared.request.params.has('person') || cleared.request.params.has('state')).toBe(false);
    cleared.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();
    expect(page.querySelector('.chips')).toBeNull();
    expect(words(page.querySelector('.regmsg h2'))).toBe('Nothing in the log');
  });

  it('removes one filter by its chip, and changes how far back it looks', async () => {
    const fixture = render({ state: 'acknowledged', record: 'keystone' });
    const page = await answer(fixture, []);
    [...page.querySelectorAll<HTMLButtonElement>('.chips .lchip')].find((b) => words(b).startsWith('State'))!.click();
    TestBed.tick();
    const after = request();
    expect([after.request.params.get('record'), after.request.params.has('state')]).toEqual(['keystone', false]);
    after.flush({ entries: [], total: 0, page: 1, pageSize: 25, runs: [] });
    await fixture.whenStable();

    const days = page.querySelector<HTMLSelectElement>('#f-date')!;
    days.value = '365';
    days.dispatchEvent(new Event('change'));
    TestBed.tick();
    expect(request().request.params.get('days')).toBe('365');
  });

  it('remembers how many entries a page shows', async () => {
    const fixture = render();
    const page = await answer(fixture, [digestEntry('a@riverton.example')], 60);
    const size = page.querySelector<HTMLSelectElement>('select[aria-label="Entries per page"]')!;
    size.value = '50';
    size.dispatchEvent(new Event('change'));
    TestBed.tick();

    expect(request().request.params.get('pageSize')).toBe('50');
    expect(setPageSize).toHaveBeenCalledWith('reminders.log', 50);
    expect(show).toHaveBeenCalledWith('Showing up to 50 entries. Saved as your preference.');
  });

  it('says first when the last run couldn’t reach the relay', async () => {
    const settings = reminderSettings();
    const fixture = render(
      {},
      {
        ...settings,
        status: { ...settings.status, lastRun: run({ failed: 4, problem: 'Couldn’t reach smtp-relay.corp.riverton.example on port 587: Connection timed out' }), waiting: 4 },
      },
    );
    const page = await answer(fixture, []);

    expect(words(page.querySelector('.notice--err'))).toMatch(
      /^4 Waiting Today’s run couldn’t send through the mail relay Couldn’t reach smtp-relay\.corp\.riverton\.example on port 587: Connection timed out\. 4 digests weren’t sent\. They’ll be tried again at the next run, tomorrow at \d\d:\d\d\. Nothing is lost, and nobody gets a digest twice\. Test the relay$/,
    );
    expect(page.querySelector('.notice--err a')!.getAttribute('href')).toBe('/settings/reminders#s5');
  });

  it('says when the log couldn’t be read, keeping the filters, and tries again', async () => {
    const fixture = render({ record: 'harbor' });
    request().flush(null, { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(words(page.querySelector('.regmsg h2'))).toBe('The log didn’t load');

    [...page.querySelectorAll<HTMLButtonElement>('.regmsg button')].find((b) => words(b) === 'Try again')!.click();
    TestBed.tick();
    expect(request().request.params.get('record')).toBe('harbor');
  });
});
~~~~

- [ ] **Step 2: Run them and see them fail**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -oE "^✘ \[ERROR\] [^[]+" | sort -u | head -4)
~~~~

Expected:

~~~~text
✘ [ERROR] Could not resolve "./reminder-log-view"
✘ [ERROR] Could not resolve "./reminders-log-page"
✘ [ERROR] TS2307: Cannot find module './reminder-log-view' or its corresponding type declarations. 
✘ [ERROR] TS2307: Cannot find module './reminders-log-page' or its corresponding type declarations. 
~~~~

- [ ] **Step 3: The log's lines, the page and the route**

In `client/src/app/preferences/preferences.service.ts`, replace:

~~~~ts
export type DashboardPanelKey = 'dashboard.expiring' | 'dashboard.review' | 'dashboard.incomplete' | 'dashboard.recent';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge' | 'search' | DashboardPanelKey;

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;
~~~~

with:

~~~~ts
export type DashboardPanelKey = 'dashboard.expiring' | 'dashboard.review' | 'dashboard.incomplete' | 'dashboard.recent';

/** The lists whose page size is remembered, by their key in `pageSizes`. */
export type ListKey = 'systems' | 'knowledge' | 'search' | 'reminders.log' | DashboardPanelKey;

/** A user's preferences as the API stores them: `theme`, `pageSizes` and any key a later client adds. */
export type Preferences = Record<string, unknown>;
~~~~

Create `client/src/app/settings/reminder-log-view.ts`:

~~~~ts
import type { ReminderLogEntry, ReminderLogItem, ReminderRun } from '../api/types';
import { formatShortDay } from '../shared/dates';
import { clockTime, kindLabel, ordinal, sentenceList, windowLabel } from '../reminders/reminder-view';
import { statusMoment } from './reminder-status';

/** The log's states, as its State filter offers them and the API takes them. */
export const LOG_STATES = [
  { value: '', label: 'Any state' },
  { value: 'delivered', label: 'Delivered' },
  { value: 'notDelivered', label: 'Not delivered' },
  { value: 'acknowledged', label: 'Acknowledged' },
  { value: 'closed', label: 'Closed' },
] as const;

export type LogState = (typeof LOG_STATES)[number]['value'];

/** How far back the log goes, as its Date filter offers it. */
export const LOG_DAYS = [
  { value: 7, label: 'Last 7 days' },
  { value: 30, label: 'Last 30 days' },
  { value: 90, label: 'Last 90 days' },
  { value: 365, label: 'Last year' },
] as const;

/** A reminder in a log line: its record (a component after its system), what it is, and where to open it. */
export interface LogItem {
  readonly record: string;
  readonly link: readonly string[];
  readonly what: string;
  readonly mono: boolean;
}

/** A line of the log as the page shows it. */
export interface LogRow {
  readonly key: string;
  readonly time: string;
  readonly event: string;
  readonly tone: '' | 'fail' | 'ack' | 'closed';
  readonly title: string;
  readonly link: readonly string[] | null;
  readonly items: readonly LogItem[];
  readonly sub: string | null;
  readonly mono: boolean;
  readonly note: string | null;
  readonly error: string | null;
  readonly text: string | null;
  readonly email: string | null;
  readonly person: string | null;
  readonly tag: { readonly label: string; readonly tone: 'go' | 'crit' | 'ack' | 'quiet' };
  readonly small: string | null;
}

/** A day of the log: its heading, what its run did, and its lines. */
export interface LogDay {
  readonly day: string;
  readonly heading: string;
  readonly run: string | null;
  readonly rows: readonly LogRow[];
}

const headingFormat = new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric' });

/** The reader's own day of a moment: "2026-10-03". */
export function localDay(moment: string): string {
  const at = new Date(moment);
  return `${at.getFullYear()}-${String(at.getMonth() + 1).padStart(2, '0')}-${String(at.getDate()).padStart(2, '0')}`;
}

function count(n: number, one: string, many: string): string {
  return `${n} ${n === 1 ? one : many}`;
}

/** What a day's run did: "Run at 07:00 on vitals-app-02 · 3 digests · 1 not delivered". */
export function runWords(run: ReminderRun): string {
  const parts = [`Run at ${clockTime(run.startedAt)} on ${run.server}`];
  if (run.state === 'running') {
    parts.push('still running');
  } else if (run.state === 'failed') {
    parts.push(`stopped: ${run.problem ?? 'see the server’s log'}`);
  } else {
    if (run.problem) {
      parts.push('couldn’t reach the relay', `${count(run.failed, 'digest', 'digests')} waiting`);
    } else {
      parts.push(run.digests === 0 ? 'nothing new was due' : count(run.digests, 'digest', 'digests'));
      if (run.retried > 0) {
        parts.push(count(run.retried, 'retry', 'retries'));
      }

      if (run.failed > 0) {
        parts.push(`${run.failed} not delivered`);
      }
    }
  }

  return parts.join(' · ');
}

function recordOf(item: ReminderLogItem): Pick<LogItem, 'record' | 'link'> {
  return item.recordKind === 'component'
    ? { record: `${item.systemName} › ${item.recordName}`, link: ['/components', item.recordId] }
    : { record: item.recordName, link: ['/systems', item.recordId] };
}

/** What a reminder in a digest was: "svc_harbor_sftp · Secret · 30 days", "Review overdue (3rd reminder)". */
function whatOf(item: ReminderLogItem, digest: boolean): string {
  if (item.subject === 'review') {
    return digest && item.ordinal && item.ordinal > 1 ? `Review overdue (${ordinal(item.ordinal)} reminder)` : 'Review overdue';
  }

  const parts = [item.name, kindLabel(item)];
  if (digest && item.window !== null) {
    parts.push(windowLabel(item.window));
  }

  return parts.join(' · ');
}

/** A digest about several records, by their systems: "Harbor HR and Permit Portal", "Harbor HR, Permit Portal and 2 more". */
function titleOf(systems: readonly string[]): string {
  return systems.length <= 3 ? sentenceList(systems) : `${systems[0]}, ${systems[1]} and ${systems.length - 2} more`;
}

const CLOSED: Record<string, string> = {
  renewed: 'Renewed',
  removed: 'Removed from the record',
  reviewed: 'Reviewed',
  rescheduled: 'Review date moved',
  archived: 'The record was archived',
};

function closedText(entry: ReminderLogEntry, item: ReminderLogItem | undefined): string {
  const reason = entry.reason ?? 'removed';
  if (reason === 'renewed' && entry.changedTo && item) {
    return `Renewed: its expiry date changed from ${formatShortDay(item.dueOn)}, ${item.dueOn.slice(0, 4)} to ${formatShortDay(entry.changedTo)}, ${entry.changedTo.slice(0, 4)}.`;
  }

  if (reason === 'rescheduled' && entry.changedTo) {
    return `Review date moved to ${formatShortDay(entry.changedTo)}, ${entry.changedTo.slice(0, 4)}.`;
  }

  return `${CLOSED[reason] ?? 'Closed'}.`;
}

/** Each digest, acknowledgement and closing as a line, with what its State column says. */
export function logRow(entry: ReminderLogEntry, index: number, nextRunAt: string | null, now: Date): LogRow {
  const items = entry.items.map((item) => ({ ...recordOf(item), what: whatOf(item, entry.kind === 'digest'), mono: false }));
  const first = entry.items[0];
  const records = [...new Set(items.map((i) => i.record))];
  const one = items.length === 1;
  const base = {
    key: `${entry.at}-${index}`,
    time: clockTime(entry.at),
    title: records.length <= 1 ? (records[0] ?? 'A reminder since removed') : titleOf([...new Set(entry.items.map((i) => i.systemName))]),
    link: records.length === 1 ? (items[0]?.link ?? null) : null,
    items: one ? [] : items,
    sub: one ? items[0]!.what : null,
    mono: false,
    note: null,
    error: null,
    text: null,
    email: null,
    person: null,
    small: null,
  };

  if (entry.kind === 'acknowledged') {
    const until = entry.quietUntil;
    const small = !first || !until ? 'Quiet until it changes' : first.subject === 'review' ? `Quiet until ${formatShortDay(until)}` : until >= first.dueOn ? `Quiet until it expires on ${formatShortDay(first.dueOn)}` : `Quiet until ${formatShortDay(until)}`;
    return {
      ...base,
      event: 'Acknowledged',
      tone: 'ack',
      sub: first ? (first.subject === 'review' ? 'Review overdue' : first.name) : null,
      mono: first?.kind === 'certificate' || first?.kind === 'secret',
      items: [],
      note: entry.note,
      person: entry.by ?? 'Someone',
      tag: { label: 'Quiet', tone: 'ack' },
      small,
    };
  }

  if (entry.kind === 'closed') {
    return {
      ...base,
      event: 'Closed',
      tone: 'closed',
      items: [],
      sub: first ? whatOf(first, false) : null,
      text: closedText(entry, first),
      person: entry.by ?? 'VITALS',
      tag: { label: 'Closed', tone: 'quiet' },
    };
  }

  const state = entry.deliveryState;
  const next = nextRunAt ? `Next try ${statusMoment(nextRunAt, now).replace(/^(Today|Tomorrow|Yesterday), /, '')}.` : 'Tried again when reminders are on.';
  const tries = entry.attempts > 1 ? ` Tried ${entry.attempts} times.` : '';
  const digest = { ...base, email: entry.email };
  switch (state) {
    case 'delivered':
      return { ...digest, event: 'Digest sent', tone: '', tag: { label: 'Delivered', tone: 'go' }, small: entry.attempts > 1 ? `On the ${ordinal(entry.attempts)} try.` : null };
    case 'gaveUp':
      return { ...digest, event: 'Not delivered', tone: 'fail', error: `${entry.problem ?? 'The relay didn’t take it.'}${tries}`, tag: { label: 'Gave up', tone: 'crit' }, small: 'Not tried again.' };
    case 'unconfirmed':
      return { ...digest, event: 'Digest sent', tone: '', text: entry.problem, tag: { label: 'Unconfirmed', tone: 'quiet' } };
    case 'withdrawn':
      return { ...digest, event: 'Not sent', tone: '', text: entry.problem, tag: { label: 'Withdrawn', tone: 'quiet' } };
    case 'sending':
      return { ...digest, event: 'Digest', tone: '', tag: { label: 'Sending', tone: 'quiet' } };
    default: {
      if (state === 'pending' && !entry.problem) {
        return { ...digest, event: 'Digest', tone: '', tag: { label: 'Waiting', tone: 'quiet' }, small: 'Goes at the next run.' };
      }

      const fix = entry.email && entry.problem?.includes(entry.email) && first ? ` If the address is wrong, fix ${first.recordName}’s contacts.` : '';
      return { ...digest, event: 'Not delivered', tone: 'fail', error: `${entry.problem ?? 'The relay didn’t take it.'}${tries}`, tag: { label: 'Will retry', tone: 'crit' }, small: `${next}${fix}` };
    }
  }
}

/** The page's lines by the reader's day, newest first, each day with what its run did. */
export function logDays(entries: readonly ReminderLogEntry[], runs: readonly ReminderRun[], nextRunAt: string | null, now: Date): LogDay[] {
  const days: { day: string; rows: LogRow[] }[] = [];
  entries.forEach((entry, i) => {
    const day = localDay(entry.at);
    const row = logRow(entry, i, nextRunAt, now);
    const last = days.at(-1);
    if (last?.day === day) {
      last.rows.push(row);
    } else {
      days.push({ day, rows: [row] });
    }
  });

  return days.map(({ day, rows }) => {
    const run = runs.find((r) => localDay(r.startedAt) === day);
    return { day, heading: headingFormat.format(new Date(`${day}T12:00:00`)), run: run ? runWords(run) : null, rows };
  });
}
~~~~

Create `client/src/app/settings/reminders-log-page.ts`:

~~~~ts
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { type ReminderLog, type ReminderSettings, apiBase } from '../api/types';
import { PreferencesService } from '../preferences/preferences.service';
import { CLOCK } from '../shared/dates';
import { FILTER_DELAY_MS, debounced } from '../shared/debounced';
import { Icon } from '../shared/icon';
import { PAGE_SIZES, Pager } from '../shared/pager';
import { loadFailure } from '../shared/problems';
import { ToastService } from '../shared/toast.service';
import { LOG_DAYS, LOG_STATES, type LogState, logDays } from './reminder-log-view';
import { statusMoment } from './reminder-status';

function stateOf(value: string | null): LogState {
  return LOG_STATES.some((s) => s.value === value) ? (value as LogState) : '';
}

function daysOf(value: string | null): number {
  return LOG_DAYS.some((d) => String(d.value) === value) ? Number(value) : 7;
}

/**
 * The Reminders log (sub-project 5 spec 3 "5b"; the approved sample reminders-admin.html), for Administrators: every
 * digest sent (to whom, delivered or not, and when it is tried again), every acknowledgement with its note, and every
 * reminder that closed, newest first, by day with what that day's run did. Filtered by record, recipient or person,
 * state and how far back, as a register is; paged, its size remembered. When the last run couldn't reach the relay,
 * it says so first.
 */
@Component({
  selector: 'app-reminders-log-page',
  imports: [Icon, Pager, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reminders-log-page.html',
  styles: `
    .reg__filters--log { grid-template-columns: minmax(0, 1.4fr) minmax(0, 1.3fr) minmax(0, 1fr) minmax(0, 1fr); }
    .chips { display: flex; flex-wrap: wrap; gap: var(--s-1) var(--s-2); align-items: center; padding: var(--s-2) var(--s-4); border-bottom: var(--line) solid var(--c-hairline); font-size: var(--fs-sm); color: var(--c-steel); }
    .lchip { display: inline-flex; align-items: center; gap: var(--s-1); height: var(--control-h-sm); padding: 0 var(--s-1) 0 var(--s-2); border: var(--line) solid var(--c-steel); border-radius: var(--r-1); background: var(--c-raised); font-size: var(--fs-sm); }
    .logtbl td { vertical-align: top; }
    .logtbl .col-when { width: var(--col-when); }
    .logtbl .col-ev { width: var(--col-ev); }
    .logtbl .col-state { width: var(--col-state); }
    .logtbl .grp th { font: 700 var(--fs-sm)/1.2 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; color: var(--c-ink); background: var(--c-panel); padding-top: var(--s-2); padding-bottom: var(--s-2); }
    .logtbl .grp th span { font: 400 var(--fs-xs)/1.2 var(--f-body); text-transform: none; letter-spacing: 0; color: var(--c-steel); margin-left: var(--s-2); }
    .lrec { display: block; font-weight: 600; }
    .lrec a { color: var(--c-ink); text-decoration: none; }
    .lrec a:hover { color: var(--c-link); text-decoration: underline; }
    .cell-sub.mono { font: 400 var(--fs-mono)/1.4 var(--f-mono); }
    .ltext { font-size: var(--fs-sm); color: var(--c-steel); margin-top: var(--s-1); }
    .lerr { color: var(--c-red); margin-top: var(--s-1); }
    .lnote { margin-top: var(--s-1); max-width: var(--prose-w); white-space: pre-line; }
    .lnote::before { content: '“'; }
    .lnote::after { content: '”'; }
    .dsum > summary { display: inline-flex; align-items: center; gap: var(--s-1); cursor: pointer; color: var(--c-link); font-size: var(--fs-sm); font-weight: 600; list-style: none; }
    .dsum > summary::-webkit-details-marker { display: none; }
    .dsum[open] > summary app-icon { transform: rotate(90deg); }
    .items { display: flex; flex-direction: column; gap: var(--s-1); margin: var(--s-1) 0 0; padding: 0; list-style: none; font-size: var(--fs-sm); }
    .state { display: inline-flex; flex-direction: column; align-items: flex-start; gap: var(--s-0); }
    .state small { font-size: var(--fs-xs); color: var(--c-steel); }
    .stag--ack { background: var(--c-amber-soft); border-color: var(--c-amber-line); color: var(--c-ink); }
    .stag--ack > span:first-child::before { content: ''; width: var(--s-2); height: var(--s-2); background: var(--c-amber); border: var(--line) solid var(--c-amber-line); }
    .addr-chip { padding: 0 var(--s-1); border: var(--line) solid var(--c-hairline-strong); border-radius: var(--r-1); background: var(--c-panel); font: 400 var(--fs-mono-sm)/1.6 var(--f-mono); overflow-wrap: anywhere; display: inline-block; }
    .addr-chip.is-fail { border-color: var(--c-red); background: var(--c-red-soft); }
    .ev { display: inline-flex; align-items: center; gap: var(--s-1); font: 700 var(--fs-2xs)/1.3 var(--f-label); letter-spacing: var(--tracking-label); text-transform: uppercase; white-space: nowrap; }
    .ev::before { content: ''; flex: none; width: var(--s-2); height: var(--s-2); border: var(--line) solid var(--c-ink); background: var(--c-ink); }
    .ev--fail { color: var(--c-red); }
    .ev--fail::before { border-color: var(--c-red); background: var(--c-red); }
    .ev--ack::before { background: var(--c-amber); border-color: var(--c-amber-line); }
    .ev--closed { color: var(--c-go); }
    .ev--closed::before { background: var(--c-go); border-color: var(--c-go); }
    .lfoot { display: flex; justify-content: space-between; align-items: center; gap: var(--s-3); flex-wrap: wrap; padding: var(--s-2) var(--s-4); border-top: var(--line-2) solid var(--c-plate-edge); background: var(--c-panel); font-size: var(--fs-sm); color: var(--c-steel); }
    @media (max-width: 1100px) { .reg__filters--log { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    @media (max-width: 700px) {
      .reg__filters--log { grid-template-columns: minmax(0, 1fr); }
      .tbl--stack .grp { display: block; }
      .tbl--stack .grp th { display: block; padding: var(--s-2) var(--s-4); white-space: normal; }
      .logtbl .grp th span { display: block; margin: var(--s-0) 0 0; }
      .logtbl td.col-when, .logtbl td.col-ev, .logtbl td.col-state { width: 100%; }
    }
    @media (forced-colors: active) { .ev::before { forced-color-adjust: none; } }
  `,
})
export class RemindersLogPage {
  private readonly preferences = inject(PreferencesService);
  private readonly toasts = inject(ToastService);
  private readonly now = inject(CLOCK);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;

  protected readonly states = LOG_STATES;
  protected readonly dayChoices = LOG_DAYS;
  protected readonly sizes = PAGE_SIZES;

  protected readonly record = signal(this.params.get('record') ?? '');
  protected readonly person = signal(this.params.get('person') ?? '');
  protected readonly state = signal<LogState>(stateOf(this.params.get('state')));
  protected readonly days = signal(daysOf(this.params.get('days')));
  protected readonly pageSize = linkedSignal(() => this.preferences.pageSize('reminders.log'));

  private readonly settledRecord = debounced(this.record, FILTER_DELAY_MS);
  private readonly settledPerson = debounced(this.person, FILTER_DELAY_MS);

  /** The page asked for: any change to what is asked starts again at page 1. */
  protected readonly page = linkedSignal({
    source: () => [this.settledRecord(), this.settledPerson(), this.state(), this.days(), this.pageSize()],
    computation: () => 1,
  });

  protected readonly settings = httpResource<ReminderSettings>(() => `${apiBase}/settings/reminders`);

  protected readonly log = httpResource<ReminderLog>(() => {
    const params: Record<string, string | number> = { days: this.days(), page: this.page(), pageSize: this.pageSize() };
    const record = this.settledRecord().trim();
    const person = this.settledPerson().trim();
    if (record) {
      params['record'] = record;
    }

    if (person) {
      params['person'] = person;
    }

    if (this.state()) {
      params['state'] = this.state();
    }

    return { url: `${apiBase}/reminders`, params };
  });

  /** The page on screen: the last one that arrived, so the lines stay while the next page loads. */
  protected readonly shown = linkedSignal<ReminderLog | undefined, ReminderLog | undefined>({
    source: () => (this.log.hasValue() ? this.log.value() : undefined),
    computation: (next, previous) => next ?? previous?.value,
  });

  protected readonly failure = computed(() => (this.log.error() ? loadFailure(this.log.error()) : null));

  protected readonly dayList = computed(() => {
    const log = this.shown();
    const settings = this.settings.hasValue() ? this.settings.value() : undefined;
    return log ? logDays(log.entries, log.runs, settings?.status.nextRunAt ?? null, this.now()) : [];
  });

  protected readonly daysLabel = computed(() => (LOG_DAYS.find((d) => d.value === this.days())?.label ?? '').toLowerCase());

  /** The strip's right end: when the run goes, in the server's zone. */
  protected readonly runLine = computed(() => {
    const settings = this.settings.hasValue() ? this.settings.value() : undefined;
    return !settings ? '' : settings.enabled ? `Daily run ${settings.runAt} ${settings.timeZone}` : 'Reminders are off';
  });

  /** The filters in use, as chips that each remove theirs. */
  protected readonly chips = computed(() => {
    const chips: { key: 'record' | 'person' | 'state'; label: string }[] = [];
    if (this.record().trim()) {
      chips.push({ key: 'record', label: `Record: ${this.record().trim()}` });
    }

    if (this.person().trim()) {
      chips.push({ key: 'person', label: `Recipient: ${this.person().trim()}` });
    }

    if (this.state()) {
      chips.push({ key: 'state', label: `State: ${LOG_STATES.find((s) => s.value === this.state())!.label}` });
    }

    return chips;
  });

  /** The last run couldn't send through the relay: its digests wait for the next. */
  protected readonly relayDown = computed(() => {
    const settings = this.settings.hasValue() ? this.settings.value() : undefined;
    const run = settings?.status.lastRun;
    if (!settings || !run?.problem || run.state !== 'finished' || settings.status.waiting === 0) {
      return null;
    }

    const day = new Date(run.startedAt).toDateString() === this.now().toDateString() ? 'Today’s' : 'The last';
    const moment = settings.status.nextRunAt ? statusMoment(settings.status.nextRunAt, this.now()) : null;
    const soon = moment?.match(/^(Today|Tomorrow), .* at (.*)$/);
    const next = !moment ? 'once reminders are on again' : `at the next run, ${soon ? `${soon[1]!.toLowerCase()} at ${soon[2]}` : moment}`;
    const waiting = settings.status.waiting;
    return {
      waiting,
      title: `${day} run couldn’t send through the mail relay`,
      text: `${run.problem}. ${waiting === 1 ? '1 digest wasn’t' : `${waiting} digests weren’t`} sent. ${waiting === 1 ? 'It’ll' : 'They’ll'} be tried again ${next}. Nothing is lost, and nobody gets a digest twice.`,
    };
  });

  constructor() {
    // The pager doesn't keep the page in range when the total shrinks.
    effect(() => {
      const total = this.shown()?.total;
      if (total !== undefined) {
        const last = Math.max(1, Math.ceil(total / this.pageSize()));
        if (untracked(this.page) > last) {
          this.page.set(last);
        }
      }
    });
  }

  protected text(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }

  protected setState(event: Event): void {
    this.state.set(stateOf(this.text(event)));
  }

  protected setDays(event: Event): void {
    this.days.set(daysOf(this.text(event)));
  }

  protected clear(key: 'record' | 'person' | 'state' | 'all', focus: HTMLInputElement): void {
    if (key === 'record' || key === 'all') {
      this.record.set('');
    }

    if (key === 'person' || key === 'all') {
      this.person.set('');
    }

    if (key === 'state' || key === 'all') {
      this.state.set('');
    }

    focus.focus();
  }

  protected setPageSize(event: Event): void {
    const size = Number(this.text(event));
    this.pageSize.set(size);
    this.preferences.setPageSize('reminders.log', size);
    this.toasts.show(`Showing up to ${size} entries. Saved as your preference.`);
  }
}
~~~~

Create `client/src/app/settings/reminders-log-page.html`:

~~~~html
<section class="screen" aria-labelledby="page-title">
  <div class="page-head">
    <div>
      <p class="eyebrow">Administration <span class="adminbadge"><app-icon name="lock" size="xs" />Administrators only</span></p>
      <h1 class="page-title" id="page-title" tabindex="-1" data-focus>Reminders log</h1>
      <p class="page-sub">Every digest sent, every delivery that failed and when it will be tried again, and every acknowledgement with its note. Newest first.</p>
    </div>
    <div class="actions"><a class="btn" routerLink="/settings/reminders"><app-icon name="bell" />Reminder settings</a></div>
  </div>

  @if (relayDown(); as down) {
    <div class="notices">
      <section class="notice notice--err" aria-labelledby="ln-down">
        <div class="notice__k"><span class="notice__big">{{ down.waiting }}</span><span class="notice__small">Waiting</span></div>
        <div class="notice__txt">
          <h2 id="ln-down">{{ down.title }}</h2>
          <p>{{ down.text }}</p>
        </div>
        <div class="notice__act"><a class="btn btn--sm" routerLink="/settings/reminders" fragment="s5"><app-icon name="send" size="xs" />Test the relay</a></div>
      </section>
    </div>
  }

  <section class="reg" aria-labelledby="page-title">
    <div class="reg__strip" aria-hidden="true"><span>VITALS · Reminders log</span><span></span><span>{{ runLine() }}</span></div>
    <form class="reg__filters reg__filters--log" role="search" aria-label="Filter the log" (submit)="$event.preventDefault()">
      <div class="fcell">
        <label class="label" for="f-rec">Record</label>
        <div class="qbox">
          <app-icon name="search" />
          <input #rec class="input input--sm" id="f-rec" type="search" placeholder="Any record" autocomplete="off" spellcheck="false" maxlength="100" [value]="record()" (input)="record.set(text($event))" />
        </div>
      </div>
      <div class="fcell">
        <label class="label" for="f-to">Recipient or person</label>
        <div class="qbox">
          <app-icon name="user" />
          <input class="input input--sm" id="f-to" type="search" placeholder="Any address or name" autocomplete="off" spellcheck="false" maxlength="100" [value]="person()" (input)="person.set(text($event))" />
        </div>
      </div>
      <div class="fcell">
        <label class="label" for="f-state">State</label>
        <span class="select select--block">
          <select id="f-state" (change)="setState($event)">
            @for (s of states; track s.value) {
              <option [value]="s.value" [selected]="state() === s.value">{{ s.label }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
      <div class="fcell">
        <label class="label" for="f-date">Date</label>
        <span class="select select--block">
          <select id="f-date" (change)="setDays($event)">
            @for (d of dayChoices; track d.value) {
              <option [value]="d.value" [selected]="days() === d.value">{{ d.label }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </div>
    </form>

    @if (chips().length > 0) {
      <div class="chips">
        Filtered by
        @for (chip of chips(); track chip.key) {
          <button class="lchip" type="button" (click)="clear(chip.key, rec)">{{ chip.label }}<app-icon name="x" size="xs" /><span class="sr-only">, remove</span></button>
        }
        <button class="linkbtn" type="button" (click)="clear('all', rec)">Clear all</button>
      </div>
    }

    <div class="reg__status">
      <p role="status">
        @if (failure()) {
          Nothing to show.
        } @else if (!shown()) {
          Loading the log…
        } @else {
          <strong>{{ shown()!.total === 1 ? '1 entry' : shown()!.total + ' entries' }}</strong> · {{ daysLabel() }}
        }
      </p>
      <label class="rpp">Show
        <span class="select select--sm">
          <select aria-label="Entries per page" (change)="setPageSize($event)">
            @for (size of sizes; track size) {
              <option [value]="size" [selected]="size === pageSize()">{{ size }}</option>
            }
          </select>
          <app-icon name="down" size="xs" />
        </span>
      </label>
    </div>

    @if (failure(); as failure) {
      <div class="regmsg">
        <span class="slot slot--err" aria-hidden="true"><app-icon name="alert" size="md" /></span>
        <div class="regmsg__body" role="alert">
          <h2>The log didn’t load</h2>
          <p>{{ failure }} Your filters are kept.</p>
          <div class="actions"><button class="btn" type="button" (click)="log.reload()"><app-icon name="retry" />Try again</button></div>
        </div>
      </div>
    } @else if (shown()?.total === 0) {
      <div class="regmsg">
        <span class="slot" aria-hidden="true">0</span>
        <div class="regmsg__body">
          @if (chips().length > 0) {
            <h2>No entries match</h2>
            <p>Nothing in the {{ daysLabel() }} matches these filters. Try a longer date range, or clear a filter.</p>
            <div class="actions"><button class="btn" type="button" (click)="clear('all', rec)">Clear filters</button></div>
          } @else {
            <h2>Nothing in the log</h2>
            <p>No digest went out in the {{ daysLabel() }}, nobody acknowledged a reminder, and none closed.</p>
          }
        </div>
      </div>
    } @else if (shown()) {
      <table class="tbl tbl--stack logtbl" [attr.aria-busy]="log.isLoading()">
        <caption class="sr-only">The reminders log, newest first</caption>
        <thead>
          <tr>
            <th scope="col" class="col-when">Time</th>
            <th scope="col" class="col-ev">Entry</th>
            <th scope="col">Record and item</th>
            <th scope="col">Recipient or person</th>
            <th scope="col" class="col-state">State</th>
          </tr>
        </thead>
        @for (day of dayList(); track day.day) {
          <tbody>
            <tr class="grp">
              <th scope="colgroup" colspan="5">{{ day.heading }}@if (day.run) {<span>{{ day.run }}</span>}</th>
            </tr>
            @for (row of day.rows; track row.key) {
              <tr>
                <td class="col-when"><span class="mono">{{ row.time }}</span></td>
                <td class="col-ev" data-label="Entry"><span class="ev" [class.ev--fail]="row.tone === 'fail'" [class.ev--ack]="row.tone === 'ack'" [class.ev--closed]="row.tone === 'closed'">{{ row.event }}</span></td>
                <td data-label="Record">
                  <span class="lrec">
                    @if (row.link) {
                      <a [routerLink]="row.link" fragment="sec-panel-reminders">{{ row.title }}</a>
                    } @else {
                      {{ row.title }}
                    }
                  </span>
                  @if (row.items.length > 0) {
                    <details class="dsum">
                      <summary><app-icon name="chev" size="xs" />{{ row.items.length }} items</summary>
                      <ul class="items">
                        @for (item of row.items; track $index) {
                          <li><a [routerLink]="item.link" fragment="sec-panel-reminders">{{ item.record }}</a> · {{ item.what }}</li>
                        }
                      </ul>
                    </details>
                  } @else if (row.sub) {
                    <span class="cell-sub" [class.mono]="row.mono">{{ row.sub }}</span>
                  }
                  @if (row.note) {
                    <p class="lnote">{{ row.note }}</p>
                  }
                  @if (row.error) {
                    <p class="lerr">{{ row.error }}</p>
                  }
                  @if (row.text) {
                    <p class="ltext">{{ row.text }}</p>
                  }
                </td>
                <td [attr.data-label]="row.email ? 'To' : 'By'">
                  @if (row.email) {
                    <span class="addr-chip" [class.is-fail]="row.tag.tone === 'crit'">{{ row.email.slice(0, row.email.indexOf('@') + 1) }}<wbr />{{ row.email.slice(row.email.indexOf('@') + 1) }}</span>
                  } @else {
                    <b>{{ row.person }}</b>
                  }
                </td>
                <td class="col-state" data-label="State">
                  <span class="state">
                    <span class="stag" [class.stag--go]="row.tag.tone === 'go'" [class.stag--outline-crit]="row.tag.tone === 'crit'" [class.stag--ack]="row.tag.tone === 'ack'" [class.stag--quiet]="row.tag.tone === 'quiet'"><span>{{ row.tag.label }}</span></span>
                    @if (row.small) {
                      <small>{{ row.small }}</small>
                    }
                  </span>
                </td>
              </tr>
            }
          </tbody>
        }
      </table>
    }
    <div class="lfoot">
      <span>Kept for a year, then removed. Acknowledgements also stay in each record’s history.</span>
      @if (shown(); as current) {
        @if (current.total > 0) {
          <app-pager [page]="page()" [pageSize]="pageSize()" [total]="current.total" [sizeChoice]="false" label="Log pages" (pageChange)="page.set($event)" />
        }
      }
    </div>
  </section>
</section>
~~~~

In `client/src/app/app.routes.ts`, replace:

~~~~ts
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      {
        path: 'settings/reminders',
        loadComponent: () => import('./settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
        canActivate: [adminGuard],
~~~~

with:

~~~~ts
      },
      { path: 'search', loadComponent: () => import('./search/search-page').then((m) => m.SearchPage), data: { titleQuery: 'q' }, title: 'Search' },
      {
        path: 'settings/reminders/log',
        loadComponent: () => import('./settings/reminders-log-page').then((m) => m.RemindersLogPage),
        canActivate: [adminGuard],
        title: 'Reminders log',
      },
      {
        path: 'settings/reminders',
        loadComponent: () => import('./settings/reminder-settings-page').then((m) => m.ReminderSettingsPage),
        canActivate: [adminGuard],
~~~~

- [ ] **Step 4: Run the tests and see them pass**

Run:

~~~~bash
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run build 2>&1 | grep -E "index.html|eval|WARNING")
~~~~

Expected:

~~~~text
      Tests  822 passed (822)
All files pass linting.
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
~~~~

- [ ] **Step 5: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/src/app/app.routes.ts client/src/app/preferences/preferences.service.ts client/src/app/settings/reminder-log-view.ts client/src/app/settings/reminders-log-page.html client/src/app/settings/reminders-log-page.ts
git add client/src/app/reminders/testing.ts client/src/app/settings/reminder-log-view.spec.ts client/src/app/settings/reminders-log-page.spec.ts
git commit -q -F - <<'EOF'
feat(client): the Reminders log page

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 15: Reminders end to end

Decision 110 (spec 5 section 6: "the settings page with a fake SMTP server capturing a test email"; the brief: never real email). `e2e/smtp-sink.ts` is a mail relay in the test's own process, on 127.0.0.1 on a port the system picks, that keeps every message and sends nothing anywhere (and refuses chosen addresses). `e2e/reminders.spec.ts` gives the development administrator Marcus Lee's address, sets the relay up on the settings page, sends a test email (the sink has it), turns reminders on and waits for the day's run (the job looks once a minute), then checks one digest a person, Dana's content and links, the log (the refused address will retry), acknowledging from the dashboard and from Ana's email link, and axe in light and dark on the settings page, the log, the dialog and the record's reminders; whatever happens, it turns reminders off, clears the address and puts the theme back, and closes its relay. `start-vitals.mjs` leaves the developer's own `Reminders__*` settings out of the run, so they can't send the sample data's digests anywhere. The users API helpers move to `support.ts`. The accessibility and screenshot tests include the two new pages, and the keyboard test expects the plate's reminder tag before the outline.

**Files:**
- Test: `client/e2e/accessibility.spec.ts`, `client/e2e/dashboard.spec.ts`, `client/e2e/reminders.spec.ts`, `client/e2e/screens.spec.ts`, `client/e2e/smtp-sink.ts`, `client/e2e/start-vitals.mjs`, `client/e2e/support.ts`

- [ ] **Step 1: The tests**

In `client/e2e/start-vitals.mjs`, replace:

~~~~js
// dotnet may live under the real home folder (~/.dotnet); the app host needs to find it once HOME moves.
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

const env = {
  ...process.env,
  HOME: home,
  USERPROFILE: home,
  APPDATA: join(home, 'AppData'),
~~~~

with:

~~~~js
// dotnet may live under the real home folder (~/.dotnet); the app host needs to find it once HOME moves.
const dotnet = realpathSync(execFileSync(process.platform === 'win32' ? 'where' : 'which', ['dotnet'], { encoding: 'utf8' }).split(/\r?\n/)[0]);

// The developer's own reminder settings (a real relay, reminders on) never reach the run: configuration wins over the
// settings page, so they would send the sample data's digests through that relay. The tests set reminders up themselves.
const inherited = Object.fromEntries(Object.entries(process.env).filter(([name]) => !/^(ASPNETCORE_|DOTNET_)?Reminders(__|:)/i.test(name)));

const env = {
  ...inherited,
  HOME: home,
  USERPROFILE: home,
  APPDATA: join(home, 'AppData'),
~~~~

Create `client/e2e/smtp-sink.ts`:

~~~~ts
// A mail relay for the end-to-end tests that keeps every message it is given and sends nothing anywhere: it listens on
// 127.0.0.1 on a free port the system picks, speaks just enough SMTP for VITALS (plain text, no sign-in), and can refuse
// chosen recipients the way a relay refuses an unknown mailbox. The test starts it and closes it; nothing else does.
import { type Server, type Socket, createServer } from 'node:net';

/** A message the sink was given: who from, to whom, and the message as sent (headers and body). */
export interface SunkMessage {
  readonly from: string;
  readonly to: readonly string[];
  readonly data: string;
}

export interface SmtpSink {
  readonly port: number;
  readonly messages: SunkMessage[];
  /** Addresses (lower case) it answers 550 to, as a relay does for a mailbox it doesn't know. */
  readonly refused: Set<string>;
  close(): Promise<void>;
}

const address = (text: string) => /<([^>]*)>/.exec(text)?.[1]?.trim().toLowerCase() ?? '';

function converse(socket: Socket, messages: SunkMessage[], refused: ReadonlySet<string>): void {
  let from = '';
  let to: string[] = [];
  let data: string[] | null = null;
  let pending = '';
  const say = (line: string) => socket.write(`${line}\r\n`);

  socket.setEncoding('utf8');
  say('220 vitals-e2e-sink ESMTP ready');
  socket.on('data', (chunk: string) => {
    pending += chunk;
    let end: number;
    while ((end = pending.indexOf('\r\n')) >= 0) {
      const line = pending.slice(0, end);
      pending = pending.slice(end + 2);
      if (data) {
        if (line === '.') {
          messages.push({ from, to, data: data.join('\r\n') });
          data = null;
          to = [];
          say('250 2.0.0 Kept');
        } else {
          data.push(line.startsWith('..') ? line.slice(1) : line);
        }

        continue;
      }

      const verb = line.slice(0, 4).toUpperCase();
      if (verb === 'EHLO') {
        say('250-vitals-e2e-sink');
        say('250-8BITMIME');
        say('250 SMTPUTF8');
      } else if (verb === 'HELO') {
        say('250 vitals-e2e-sink');
      } else if (verb === 'MAIL') {
        from = address(line);
        to = [];
        say('250 2.1.0 OK');
      } else if (verb === 'RCPT') {
        const rcpt = address(line);
        if (refused.has(rcpt)) {
          say(`550 5.1.1 <${rcpt}>: no such mailbox`);
        } else {
          to.push(rcpt);
          say('250 2.1.5 OK');
        }
      } else if (verb === 'DATA') {
        data = [];
        say('354 End data with <CR><LF>.<CR><LF>');
      } else if (verb === 'RSET') {
        from = '';
        to = [];
        say('250 2.0.0 OK');
      } else if (verb === 'NOOP') {
        say('250 2.0.0 OK');
      } else if (verb === 'QUIT') {
        say('221 2.0.0 Bye');
        socket.end();
      } else {
        say('502 5.5.2 Not implemented');
      }
    }
  });
  socket.on('error', () => socket.destroy());
}

/** Starts a sink on 127.0.0.1 on a free port. */
export async function startSmtpSink(): Promise<SmtpSink> {
  const sockets = new Set<Socket>();
  const messages: SunkMessage[] = [];
  const refused = new Set<string>();
  const server: Server = createServer((socket) => {
    sockets.add(socket);
    socket.on('close', () => sockets.delete(socket));
    converse(socket, messages, refused);
  });
  await new Promise<void>((done) => server.listen(0, '127.0.0.1', done));
  const info = server.address();
  return {
    port: typeof info === 'object' && info ? info.port : 0,
    messages,
    refused,
    close: () =>
      new Promise((done) => {
        sockets.forEach((s) => s.destroy());
        server.close(() => done());
      }),
  };
}
~~~~

Create `client/e2e/reminders.spec.ts`:

~~~~ts
import { type Page, expect, test } from '@playwright/test';
import { type SmtpSink, startSmtpSink } from './smtp-sink';
import { api, chooseTheme, expectAccessible, setEmail, signIn } from './support';

/** The Administrator's own address for the test email (Marcus Lee, as in the samples). */
const MARCUS = 'marcus.lee@riverton.example';

/** The Applications Team's address: the sink refuses it, as a relay refuses a mailbox it doesn't know. */
const APPS = 'apps@riverton.example';

/** Everyone the sample data's reminders go to: owners and internal support contacts with an email. */
const RECIPIENTS = [
  'ana.okafor@riverton.example',
  'apps@riverton.example',
  'dana.whitfield@riverton.example',
  'dba@riverton.example',
  'hris@riverton.example',
  'jordan.castillo@riverton.example',
  'nadia.kerr@riverton.example',
  'priya.raman@riverton.example',
  'servers@riverton.example',
];

interface Settings {
  enabled: boolean;
  smtp: { host: string | null; port: number; security: string; userName: string | null };
  senderName: string;
  senderAddress: string | null;
  publicBaseUrl: string | null;
  runAt: string;
  windows: number[];
  overdueRepeatDays: number;
  version: number;
  status: { lastRun: { state: string } | null };
}

/** The digests the sink was given (the test email isn't one). */
function digests(sink: SmtpSink) {
  return sink.messages.filter((m) => /^Subject: VITALS: /m.test(m.data));
}

/** A message's plain-text part, as sent. */
function plainText(data: string): string {
  const start = data.indexOf('Content-Type: text/plain');
  return data.slice(start, data.indexOf('Content-Type: text/html', start));
}

/**
 * Puts the shared sample data and the account back, whatever happened: reminders off (the relay the test used left in
 * place, harmless with them off), no email, the theme back to System. Acknowledgements stay, as they would.
 */
async function putBack(page: Page): Promise<void> {
  await page.goto('about:blank');
  const settings = (await api(page, 'GET', '/settings/reminders')).json as Settings;
  const off = await api(page, 'PUT', '/settings/reminders', {
    enabled: false,
    smtp: { ...settings.smtp, password: null },
    senderName: settings.senderName,
    senderAddress: settings.senderAddress,
    publicBaseUrl: settings.publicBaseUrl,
    runAt: settings.runAt,
    windows: settings.windows,
    overdueRepeatDays: settings.overdueRepeatDays,
    expectedVersion: settings.version,
  });
  expect(off.status).toBe(200);
  await setEmail(page, null);
  const preferences = (await api(page, 'GET', '/me/preferences')).json as Record<string, unknown>;
  expect((await api(page, 'PUT', '/me/preferences', { ...preferences, theme: 'system' })).status).toBe(200);
}

test('reminders: an Administrator sets up the relay and tests it, the run emails each person once, the log, and acknowledging from the dashboard and from an email', async ({ page }) => {
  // The run comes at the job's next look (once a minute), so this test may wait that long.
  test.setTimeout(240_000);
  const sink = await startSmtpSink();
  sink.refused.add(APPS);
  try {
    await signIn(page);
    await setEmail(page, MARCUS);
    const origin = new URL(page.url()).origin;

    // 1. The account menu leads to the Reminder settings, off as installed.
    await page.goto('/dashboard');
    await page.locator('.user__btn').click();
    await page.getByRole('menuitem', { name: 'Reminder settings' }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Reminder settings' })).toBeVisible();
    await expect(page.getByRole('switch', { name: 'Send reminder emails' })).toHaveAttribute('aria-checked', 'false');
    await expect(page.locator('app-reminder-status h2')).toHaveText('Reminders are off');

    // 2. The relay (the test's sink: plain text, no sign-in), the sender and the address; a test email goes to Marcus.
    await page.locator('#host').fill('127.0.0.1');
    await page.locator('#port').fill(String(sink.port));
    await page.getByRole('radio', { name: /^None/ }).check();
    await page.locator('#faddr').fill('vitals@riverton.example');
    await page.locator('#base').fill(origin);
    await page.locator('#runat').fill('00:00');
    await page.getByRole('button', { name: 'Send a test email' }).click();
    await expect(page.locator('.testres.is-ok')).toContainText(`Test email sent to ${MARCUS}`);
    expect(sink.messages.map((m) => [m.to.join(), /^Subject: (.*)$/m.exec(m.data)?.[1]])).toEqual([[MARCUS, 'VITALS test email']]);
    await expectAccessible(page);

    // 3. Turned on and saved: the run whose time has passed today goes at the job's next look.
    await page.getByRole('switch', { name: 'Send reminder emails' }).click();
    await expect(page.locator('.savebar__status')).toHaveText('Unsaved changes');
    await page.getByRole('button', { name: 'Save settings' }).click();
    await expect(page.getByRole('heading', { name: 'Reminder settings saved.' })).toBeFocused();
    await expect(page.locator('app-reminder-status h2')).toHaveText('Reminders are on');
    await expect.poll(async () => ((await api(page, 'GET', '/settings/reminders')).json as Settings).status.lastRun?.state ?? 'none', { timeout: 150_000, intervals: [2_000] }).toBe('finished');

    // 4. One digest a person, owners and internal contacts only; Dana's names Harbor HR and links to VITALS.
    const sent = digests(sink);
    expect(sent.map((m) => m.to.join()).sort()).toEqual(RECIPIENTS.filter((r) => r !== APPS));
    const dana = sent.find((m) => m.to.includes('dana.whitfield@riverton.example'))!;
    expect(dana.data).toMatch(/^Subject: VITALS: (1 thing needs|\d+ things need) attention on Harbor HR$/m);
    expect(plainText(dana.data)).toContain('Hello Dana,');
    expect(plainText(dana.data)).toContain(`Acknowledge: ${origin}/components/`);
    expect(dana.data).toContain('Content-Type: text/html');

    // 5. The log: every digest, the refused one tried again at the next run; narrowed to what wasn't delivered.
    await page.reload();
    await page.getByRole('link', { name: 'Reminders log', exact: true }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Reminders log' })).toBeVisible();
    await expect(page.locator('.reg__status [role="status"]')).toHaveText(`${RECIPIENTS.length} entries · last 7 days`);
    await expect(page.locator('.logtbl .grp th')).toContainText(`${RECIPIENTS.length} digests · 1 not delivered`);
    await page.locator('#f-state').selectOption('notDelivered');
    await expect(page.locator('.reg__status [role="status"]')).toHaveText('1 entry · last 7 days');
    const refused = page.locator('.logtbl tbody tr:not(.grp)');
    await expect(refused.locator('.addr-chip')).toHaveText(APPS);
    await expect(refused.locator('.col-state')).toContainText('Will retry');
    await expect(refused).toContainText('no such mailbox');
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
    }

    // 6. The dashboard: Payroll export feed's secret acknowledged with a note, which shows under its row.
    await page.goto('/dashboard');
    await page.getByRole('button', { name: 'Acknowledge svc_harbor_sftp' }).click();
    const dialog = page.getByRole('dialog', { name: 'Acknowledge reminder' });
    await expect(dialog).toBeVisible();
    await expectAccessible(page);
    await dialog.getByLabel('What was done').fill('Rotation booked with the bank for Monday.');
    await dialog.getByRole('button', { name: 'Acknowledge' }).click();
    await expect(dialog).toBeHidden();
    await expect(page.locator('.ack__note').filter({ hasText: 'Rotation booked with the bank for Monday.' })).toBeVisible();

    // 7. Ana's email link: it signs in as usual (here, already signed in), opens the record with the dialog open.
    const ana = sent.find((m) => m.to.includes('ana.okafor@riverton.example'))!;
    const link = /Acknowledge: (\S+)/.exec(plainText(ana.data))![1]!;
    expect(link.startsWith(`${origin}/components/`) || link.startsWith(`${origin}/systems/`)).toBe(true);
    await page.goto(link);
    await expect(page.getByRole('heading', { name: 'Opened from a reminder email' })).toBeVisible();
    const fromEmail = page.getByRole('dialog', { name: 'Acknowledge reminder' });
    await expect(fromEmail).toBeVisible();
    await fromEmail.getByLabel('What was done').fill('New certificate requested from the internal CA.');
    await fromEmail.getByRole('button', { name: 'Acknowledge' }).click();
    await expect(fromEmail).toBeHidden();
    await expect(page).not.toHaveURL(/acknowledge=/);
    const section = page.locator('#sec-panel-reminders');
    await expect(section).toContainText('Acknowledged');
    await expect(section).toContainText('New certificate requested from the internal CA.');
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
    }

    // 8. The log has both acknowledgements, with who and the note.
    await page.goto('/settings/reminders/log?state=acknowledged');
    await expect(page.locator('.reg__status [role="status"]')).toHaveText('2 entries · last 7 days');
    await expect(page.locator('.logtbl')).toContainText('Rotation booked with the bank for Monday.');
    await expect(page.locator('.logtbl')).toContainText('Administrator');
  } finally {
    try {
      await putBack(page);
    } finally {
      await sink.close();
    }
  }
});
~~~~

In `client/e2e/support.ts`, replace:

~~~~ts
  // The editors load with the page; it is ready once each field has one.
  await expect(page.locator('app-field-editor:empty')).toHaveCount(0);
}
~~~~

with:

~~~~ts
  // The editors load with the page; it is ready once each field has one.
  await expect(page.locator('app-field-editor:empty')).toHaveCount(0);
}

/** Calls the API as the signed-in person (the browser's cookies), with the antiforgery header; works from any page. */
export async function api(page: Page, method: string, path: string, body?: unknown): Promise<{ status: number; json: unknown }> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === 'XSRF-TOKEN')?.value ?? '';
  const response = await page.request.fetch(`/api/v1${path}`, {
    method,
    headers: { 'X-XSRF-TOKEN': decodeURIComponent(xsrf) },
    data: body,
  });
  return { status: response.status(), json: response.headers()['content-type']?.includes('json') ? await response.json() : null };
}

/** Sets the signed-in Administrator's own email address through the users API (null clears it). */
export async function setEmail(page: Page, email: string | null): Promise<void> {
  const me = (await api(page, 'GET', '/me')).json as { id: string };
  const put = await api(page, 'PUT', `/users/${me.id}`, { displayName: 'Administrator', email, roles: ['Administrator'], isActive: true });
  expect(put.status).toBe(200);
}
~~~~

In `client/e2e/dashboard.spec.ts`, replace:

~~~~ts
import { type Page, expect, test } from '@playwright/test';
import { chooseTheme, expectAccessible, signIn, words } from './support';

/** Dana Whitfield owns Harbor HR in the sample data, and is one of its internal support contacts. */
const DANA = 'dana.whitfield@riverton.example';

/** The seeded Vended System template (spec 1, 11: seeded templates have fixed ids). */
const VENDED_SYSTEM = '5eed0000-0000-7000-8000-000000000001';

/** Calls the API as the signed-in person (the browser's cookies), with the antiforgery header; works from any page. */
async function api(page: Page, method: string, path: string, body?: unknown): Promise<{ status: number; json: unknown }> {
  const xsrf = (await page.context().cookies()).find((c) => c.name === 'XSRF-TOKEN')?.value ?? '';
  const response = await page.request.fetch(`/api/v1${path}`, {
    method,
    headers: { 'X-XSRF-TOKEN': decodeURIComponent(xsrf) },
    data: body,
  });
  return { status: response.status(), json: response.headers()['content-type']?.includes('json') ? await response.json() : null };
}

/** Sets the signed-in Administrator's own email address through the users API (null clears it). */
async function setEmail(page: Page, email: string | null): Promise<void> {
  const me = (await api(page, 'GET', '/me')).json as { id: string };
  const put = await api(page, 'PUT', `/users/${me.id}`, { displayName: 'Administrator', email, roles: ['Administrator'], isActive: true });
  expect(put.status).toBe(200);
}

/** Waits for the dashboard's next answer. */
function answer(page: Page) {
~~~~

with:

~~~~ts
import { type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, setEmail, signIn, words } from './support';

/** Dana Whitfield owns Harbor HR in the sample data, and is one of its internal support contacts. */
const DANA = 'dana.whitfield@riverton.example';

/** The seeded Vended System template (spec 1, 11: seeded templates have fixed ids). */
const VENDED_SYSTEM = '5eed0000-0000-7000-8000-000000000001';

/** Waits for the dashboard's next answer. */
function answer(page: Page) {
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
    },
  },
  { name: 'a system’s page', open: openHarbor },
  {
    name: 'a component’s page with a value revealed',
    open: async (page) => {
~~~~

with:

~~~~ts
    },
  },
  { name: 'a system’s page', open: openHarbor },
  {
    name: 'the Reminder settings page',
    open: async (page) => {
      await page.goto('/settings/reminders');
      await expect(page.locator('app-reminder-status h2')).toBeVisible();
    },
  },
  {
    name: 'the Reminders log',
    open: async (page) => {
      await page.goto('/settings/reminders/log');
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
  },
  {
    name: 'a component’s page with a value revealed',
    open: async (page) => {
~~~~

In `client/e2e/accessibility.spec.ts`, replace:

~~~~ts
  const names: string[] = [];
  for (let i = 0; i < 4; i++) {
    await page.keyboard.press('Tab');
    names.push((await page.evaluate(() => document.activeElement?.textContent ?? '')).replace(/\s+/g, ' ').trim());
  }

  expect(names[0]).toBe('Overview');
  expect(names[1]).toBe('Environments 5');
});

test('focus stays visible in forced-colors mode', async ({ page }) => {
~~~~

with:

~~~~ts
  const names: string[] = [];
  for (let i = 0; i < 4; i++) {
    await page.keyboard.press('Tab');
    names.push((await page.evaluate(() => document.activeElement?.getAttribute('aria-label') ?? document.activeElement?.textContent ?? '')).replace(/\s+/g, ' ').trim());
  }

  // Harbor HR's certificate has a reminder open, and the plate's tag leads to it first.
  expect(names[0]).toMatch(/^Reminder open, cert · \d+ d$/);
  expect(names[1]).toBe('Overview');
  expect(names[2]).toBe('Environments 5');
});

test('focus stays visible in forced-colors mode', async ({ page }) => {
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c, 3a, 4 and 5a screen, wide and on a phone, light and dark, in e2e-screenshots/, to put
 * beside the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/, sub-project-3/,
 * sub-project-4/ and sub-project-5/. Nothing is compared automatically.
 */
~~~~

with:

~~~~ts
import { addDevelopedVersion2, chooseTheme, openCluster, openEdit, openHarbor, openPayrollFeed, quickSearch, signIn } from './support';

/**
 * Pictures of every 2a, 2b, 2c, 3a, 4, 5a and 5b screen, wide and on a phone, light and dark, in e2e-screenshots/, to put
 * beside the approved samples in docs/design-samples/sub-project-2a/, sub-project-2b/, sub-project-2c/, sub-project-3/,
 * sub-project-4/ and sub-project-5/. Nothing is compared automatically.
 */
~~~~

In `client/e2e/screens.spec.ts`, replace:

~~~~ts
    },
  },
  { name: 'system-page', open: openHarbor },
  { name: 'component-page', open: openPayrollFeed },
  {
    name: 'knowledge-list',
~~~~

with:

~~~~ts
    },
  },
  { name: 'system-page', open: openHarbor },
  {
    name: 'reminder-settings',
    open: async (page) => {
      await page.goto('/settings/reminders');
      await expect(page.locator('app-reminder-status h2')).toBeVisible();
    },
  },
  {
    name: 'reminders-log',
    open: async (page) => {
      await page.goto('/settings/reminders/log');
      await expect(page.locator('.reg__status [role="status"]')).toContainText('last 7 days');
    },
  },
  { name: 'component-page', open: openPayrollFeed },
  {
    name: 'knowledge-list',
~~~~

- [ ] **Step 2: Run them**

Run:

~~~~bash
(cd client && npx eslint e2e && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
  111 passed
~~~~

- [ ] **Step 3: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add client/e2e/accessibility.spec.ts client/e2e/dashboard.spec.ts client/e2e/reminders.spec.ts client/e2e/screens.spec.ts client/e2e/smtp-sink.ts client/e2e/start-vitals.mjs client/e2e/support.ts
git commit -q -F - <<'EOF'
test(e2e): reminders end to end with a mail relay of the test's own: the settings and a test email, the run, one digest a person, the log, acknowledging from the dashboard and an email's link, axe in light and dark

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

### Task 16: The README and the design log

Records Decisions 96 to 112: reminders, their settings and configuration, the job across servers, the endpoints, the screens, the review, and the upgrade (every server together; reminders start off).

**Files:**
- Modify: `README.md`, `docs/design-log.md`

- [ ] **Step 1: The README and the design log**

In `README.md`, replace:

~~~~markdown

In the app the dashboard is the start page (`/`, `/dashboard`, the rail's Dashboard). "Only mine", the review threshold ("Also show records not reviewed in 180+ days") and each panel's rows per page are saved as your preferences. Owners and contacts are matched through `RecordContacts`, and required fields left empty are read from `MissingFields`: both are rebuilt with every save, and filled in once for records saved before them when a server first starts on this version.

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

with:

~~~~markdown

In the app the dashboard is the start page (`/`, `/dashboard`, the rail's Dashboard). "Only mine", the review threshold ("Also show records not reviewed in 180+ days") and each panel's rows per page are saved as your preferences. Owners and contacts are matched through `RecordContacts`, and required fields left empty are read from `MissingFields`: both are rebuilt with every save, and filled in once for records saved before them when a server first starts on this version.

## Reminders

Once a day VITALS emails the owners and internal support contacts of each system and component about what needs them: certificates, secrets and watched dates as they reach each reminder window (90, 30 and 7 days before, unless set otherwise) and on the day itself, and reviews once they are overdue, then again every 7 days (unless set otherwise) until the record is reviewed. Each person gets one digest a day, in HTML and plain text, with everything of theirs grouped by system; each item links to its record and has an Acknowledge link. External and vendor contacts never get reminders. Reminders are off until an Administrator turns them on.

- **Setting them up:** the Reminder settings page (an Administrator's account menu, `/settings/reminders`) or `GET` and `PUT settings/reminders`: on or off, the SMTP relay (host, port, None, STARTTLS or TLS, and an optional user name and password; signing in needs STARTTLS or TLS), the sender's name and address, the public address of VITALS (every link in an email starts with it), the run time, the windows (1 to 365 days, longest first) and how often an overdue review is reminded again (1 to 90 days). "Send a test email" (`POST settings/reminders/test`) sends a short message to the Administrator's own account address through the relay on the page, saved or not, and says what went wrong in plain words. Settings under `Reminders` in the configuration win over the page and show there as read-only (see "Configuration").
- **The password** is encrypted with the secret values' key (`Secrets:Keys`), never returned (the API says only whether one is set), never logged, and recorded in the audit log only as changed. A saved password goes only to the relay it was saved for: changing the host, port, security or user name asks for it again. A password set in the configuration (`Reminders:Smtp:Password`) is used only when the host, port, security and user name are configured too, so the page can't send it to another server.
- **When it runs:** each day at the run time, in the server's time zone, on one server of however many there are (the first to claim the day's run; another takes over a run whose server stopped, without sending twice). A server that was down at the run time runs it when it starts, and a day never has two runs. Everything a run will send is recorded before anything is sent.
- **When a digest isn't delivered:** it is tried again at the next runs, up to three tries in all, and says why each time. When the relay can't be reached, the run's digests wait for the next run. A digest whose items were all acknowledged or closed meanwhile is withdrawn, and one still waiting when the person's next digest is made is merged into it.
- **Acknowledging:** an Editor or Administrator acknowledges an item from the dashboard, the record's page or the email's link, saying what was done (a note of up to 500 characters, required): it is quiet until its next window, or for a repeat (a review). `POST reminders/acknowledge` takes the record, what the reminder is about (`expiry`, with the field and item, or `review`) and its date. A reminder closes when its date is renewed or removed, its record reviewed or archived, or its review date moves to today or later. Every acknowledgement is audited.
- **Reading them:** each record's page has a Reminders section (`GET records/{id}/reminders`, everyone who can read): who the emails go to, and each reminder with its windows, what went to whom, who acknowledged it and why. Administrators read the Reminders log (`/settings/reminders/log`, `GET reminders`): every digest, acknowledgement and closing of the last 7, 30, 90 or 365 days, filtered by record, recipient or person, and state. Digests and runs are kept for a year.
- **Email links** open VITALS as any link does: someone who isn't signed in signs in first and then lands on the record. A link grants nothing by itself.

```bash
curl -s -b jar "$B/settings/reminders" | jq '{enabled, smtp, runAt, timeZone, windows, status}'
curl -s -b jar -H "X-XSRF-TOKEN: $(token)" -X POST -H 'Content-Type: application/json' \
  -d '{"recordId":"<id>","subject":"expiry","fieldKey":"certificates","itemId":"<item>","dueOn":"2026-10-15","note":"Renewal requested."}' "$B/reminders/acknowledge"
curl -s -b jar "$B/reminders?state=notDelivered&days=30" | jq '.entries[] | {at, email, deliveryState, problem}'
```

## Exports

Everyone who can read a system or component can export it, as one stand-alone HTML file, as a PDF, as a Word document (`.docx`), as Markdown (a `.zip` with an `attachments/` folder when attachments are included) or as JSON (schema `vitals.export/v1`, published at `GET exports/schema/v1`). An export is made from the record as it is now, downloaded and never kept; the audit log records who exported what, in which format and with which options. Components (for a system), knowledge entries and attachments are included unless left out; sensitive fields (secrets and certificates, metadata only) only when asked for, and then the file says so at the top (and a PDF on every page). A secret's value is never exported: a secret says only whether a value is stored in VITALS.
~~~~

In `README.md`, replace:

~~~~markdown

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme page) and the reading screens: the dashboard (the start page; see "The dashboard"), the Systems list, each system's and component's page with its on-call panel, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

~~~~

with:

~~~~markdown

## The Angular client

`client/` is the Angular app (Angular 22: standalone components, signals, zoneless, strict TypeScript, Vitest for unit tests). It has the sign-in page, the signed-in frame (the rail, and the top bar with the theme switch, the user and "Sign out", which for Administrators is an account menu on their name that also opens the Export theme, Reminder settings and Reminders log pages) and the reading screens: the dashboard (the start page; see "The dashboard"), where Editors also acknowledge reminders, the Systems list, each system's and component's page with its on-call panel and its reminders, revealing a secret value (Editors and Administrators), Mark reviewed, and the Knowledge list. Editors and Administrators also get the editing screens: New system and Add component, the edit page (`/systems/{id}/edit`, `/components/{id}/edit`), adding a field to one record, the review of someone else's changes after a conflict, the template update and Archive and Restore. Everyone can export a record from its page (Export, beside Edit), and its on-call summary from the on-call panel; on the Systems list everyone ticks systems and exports them together, and Administrators also export every system at once (Bulk export). On a record's page Editors and Administrators also add and edit knowledge entries, upload, show and delete files, and add and remove links with the record picker, which finds systems, components and databases by name and records by host name. A database server's page shows its databases and the systems that need them. The top bar's search box and the Search page search everything (see "Search"). Its look follows the approved design, Direction A (`docs/design-samples/direction-a-nameplate.html`): `client/src/styles/tokens.css` holds the design's tokens, in light and dark (dark follows the system, or `<html data-theme="dark">`), and the fonts (Barlow Condensed, Martian Mono and Public Sans, under the SIL Open Font License) are installed from npm and served by VITALS itself.

From `client/`:

~~~~

In `README.md`, replace:

~~~~markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (the dashboard, with Only mine, the review threshold and paging; reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database (attachments included), bulk exports folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

~~~~

with:

~~~~markdown
| `npm run generate:api` | Regenerates `src/app/api/schema.d.ts` from the OpenAPI document. |
| `npm run check:api` | Fails when `src/app/api/schema.d.ts` is out of date with the API. |
| `npm run e2e:install` | Installs the browser the end-to-end tests use (Chromium, for Playwright). Once per machine, and after Playwright is upgraded. |
| `npm run e2e` | The end-to-end tests (Playwright): starts VITALS with `dotnet run` and the dev server with `npm start`, on data of their own, signs in as the development administrator and walks through the screens (the dashboard, with Only mine, the review threshold and paging; reminders set up with a mail relay of the test's own that keeps every message and sends nothing anywhere, a test email, the day's run, the log, and acknowledging from the dashboard and from an email's link; reading; creating, editing and saving a system, with a refused value and a conflict; links, a database server, knowledge entries, uploads and an image in rich text; exports as HTML, PDF, Word, Markdown and JSON; an on-call summary; the export theme changed and used; a Reader's bulk export of two ticked systems and an Administrator's of every system), with axe accessibility checks in light and dark. Pictures of every screen land in `client/e2e-screenshots/`. |

The end-to-end tests start the API on port 5180 and the dev server on 4200, so those need to be free: stop your own `dotnet run` first, or give the run other ports (`VITALS_E2E_API_PORT=5380 VITALS_E2E_WEB_PORT=4400 npm run e2e`). They never touch your database, attachments, user-secrets or `~/.aspnet`: `e2e/start-vitals.mjs` gives the run a new temporary folder with its own SQLite database (attachments included), bulk exports folder, secret key and home folder, and removes it afterwards. The browser goes where Playwright keeps browsers (`PLAYWRIGHT_BROWSERS_PATH`, or its default cache folder).

~~~~

In `README.md`, replace:

~~~~markdown
| `Proxy:TrustPrivateNetworks` | `false` | When you don't know or control the load balancers' addresses: `true` believes `X-Forwarded-For` and `X-Forwarded-Proto` from any private or loopback address (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 127.0.0.0/8, fc00::/7, ::1), where in-house load balancers sit. Someone already on the internal network who can reach a server directly could then claim another address or HTTPS; neither grants access. Listing the proxies (above) is stricter. |
| `Proxy:ForwardLimit` | `1` | How many proxies in a row may have added to the forwarded headers (1 to 10), when one sits in front of another. |
| `Startup:LockTimeoutSeconds` | `300` | SQL Server: how long a server waits for another to finish migrating and seeding before it stops (1 to 3,600). |
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | This server's folder where a bulk export's `.zip` is made before it goes into the database. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself or is inside the folder VITALS serves its pages from, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxBulkExportBytes` | `1073741824` (1 GB) | The largest a bulk export's `.zip` may grow: one that passes it stops and says so ("Export fewer systems at a time"). At most 64 GB. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
~~~~

with:

~~~~markdown
| `Proxy:TrustPrivateNetworks` | `false` | When you don't know or control the load balancers' addresses: `true` believes `X-Forwarded-For` and `X-Forwarded-Proto` from any private or loopback address (10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 127.0.0.0/8, fc00::/7, ::1), where in-house load balancers sit. Someone already on the internal network who can reach a server directly could then claim another address or HTTPS; neither grants access. Listing the proxies (above) is stricter. |
| `Proxy:ForwardLimit` | `1` | How many proxies in a row may have added to the forwarded headers (1 to 10), when one sits in front of another. |
| `Startup:LockTimeoutSeconds` | `300` | SQL Server: how long a server waits for another to finish migrating and seeding before it stops (1 to 3,600). |
| `Reminders:Enabled` | (the page's; off) | Turns reminder emails on or off. Any `Reminders` setting given here wins over the Reminder settings page, which shows it as read-only; a value that isn't valid is ignored (the saved one is used), and the page says so. |
| `Reminders:Smtp:Host`, `Reminders:Smtp:Port`, `Reminders:Smtp:Security` | (the page's; port `587`, `StartTls`) | The mail relay: a host name or IP address, a port from 1 to 65535, and `None`, `StartTls` or `Tls`. |
| `Reminders:Smtp:UserName`, `Reminders:Smtp:Password` | (none) | Signing in to the relay, which needs `StartTls` or `Tls`. Set the password as an environment variable or in a secret store, with the host, port, security and user name configured too (otherwise it is ignored, and the page says so); set on the page it is stored encrypted with `Secrets:Keys`. |
| `Reminders:SenderName`, `Reminders:SenderAddress` | `VITALS`, (none) | Who reminder emails come from. Replies go to the address. |
| `Reminders:PublicBaseUrl` | (none) | The address people use to reach VITALS (`https://vitals.example.org`): every link in an email starts with it. Needed, with the relay and the sender's address, before reminders can be turned on. |
| `Reminders:RunAt` | `07:00` | When the daily run goes, as `HH:mm` in the server's time zone (keep every server in the same one). |
| `Reminders:Windows`, `Reminders:OverdueRepeatDays` | `90,30,7`, `7` | The reminder windows, longest first (a list, or `90,30,7`), and how often an overdue review is reminded again (1 to 90 days). Without `Reminders:Windows` the windows are the ones saved with VITALS's settings (`expiryReminderWindows`), which the page changes. |
| `Storage:BulkExportsPath` | `App_Data/bulk-exports` | This server's folder where a bulk export's `.zip` is made before it goes into the database. It must be a folder of its own: startup stops when it is, holds or is held by the attachments folder, when it holds VITALS itself or is inside the folder VITALS serves its pages from, or when it holds a file that isn't a bulk export's (hidden and system files such as `.DS_Store` and `Thumbs.db`, and subfolders, don't count). A relative path is relative to the API project folder. |
| `Storage:MaxBulkExportBytes` | `1073741824` (1 GB) | The largest a bulk export's `.zip` may grow: one that passes it stops and says so ("Export fewer systems at a time"). At most 64 GB. |
| `Storage:MaxAttachmentBytes` | `26214400` (25 MB) | The largest file. An upload has this limit (plus 64 KB for the form) instead of `Api:Limits:MaxRequestBodyBytes`. At most 1 GB. |
~~~~

In `README.md`, replace:

~~~~markdown
- **Rate limits count per server:** with two servers a person can make up to twice `Api:Limits:UnsafeRequestsPerWindow` changes and `Api:Limits:SearchRequestsPerWindow` searches in a window. To keep the limits, divide them by the number of servers (`Api__Limits__UnsafeRequestsPerWindow=60` and `Api__Limits__SearchRequestsPerWindow=150` for two).
- **Moving existing attachments:** attachments used to be files in `Storage:AttachmentsPath`. After the upgrade, the first server that has that folder (with files in it) copies each one into the database in the background, checks its size and SHA-256 against what was recorded when it was uploaded, and logs when it has finished. Until then a file not moved yet is read from the folder. A file that is missing or has changed is logged, left where it is and shows as "File unavailable" until an editor uploads it again. VITALS never deletes the folder or its files: once the log says the move has finished and the attachments have been checked, keep a copy and remove the folder. Upgrade one server first (the one with the folder), let the move finish, then add the others; a server without the folder leaves the move to one that has it.
- **Upgrading to the dashboard's version:** stop every server on the older version before starting the new one. The first server to start fills in the dashboard's contacts and missing fields for every record (once, under the startup lock); a server still on the older version would save records without them, and those records would show wrongly under Only mine and Incomplete until they are saved again.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.

## Test
~~~~

with:

~~~~markdown
- **Rate limits count per server:** with two servers a person can make up to twice `Api:Limits:UnsafeRequestsPerWindow` changes and `Api:Limits:SearchRequestsPerWindow` searches in a window. To keep the limits, divide them by the number of servers (`Api__Limits__UnsafeRequestsPerWindow=60` and `Api__Limits__SearchRequestsPerWindow=150` for two).
- **Moving existing attachments:** attachments used to be files in `Storage:AttachmentsPath`. After the upgrade, the first server that has that folder (with files in it) copies each one into the database in the background, checks its size and SHA-256 against what was recorded when it was uploaded, and logs when it has finished. Until then a file not moved yet is read from the folder. A file that is missing or has changed is logged, left where it is and shows as "File unavailable" until an editor uploads it again. VITALS never deletes the folder or its files: once the log says the move has finished and the attachments have been checked, keep a copy and remove the folder. Upgrade one server first (the one with the folder), let the move finish, then add the others; a server without the folder leaves the move to one that has it.
- **Upgrading to the dashboard's version:** stop every server on the older version before starting the new one. The first server to start fills in the dashboard's contacts and missing fields for every record (once, under the startup lock); a server still on the older version would save records without them, and those records would show wrongly under Only mine and Incomplete until they are saved again.
- **Reminders:** every server runs the reminder job, and one sends each day's digests: keep every server in the same time zone, as the run time is the server's. Upgrade every server together: a server on an older version neither sends reminders nor closes them when a date is renewed or a record reviewed, so until it is stopped a renewal saved there leaves its reminder open until the next run. After the upgrade reminders are off until an Administrator turns them on.
- **Backups:** the database now holds the attachments, the data-protection keys and bulk exports waiting to be downloaded, besides everything else; back it up as before, and the secret key with it.

## Test
~~~~

In `README.md`, replace:

~~~~markdown
| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments, the audit log, search's change feed and documents, and the dashboard). |
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, which limits that code to Microsoft run-time technology such as .NET, which VITALS runs on (accepted on 2026-10-07). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
| `client/` | The Angular client. |
~~~~

with:

~~~~markdown
| Path | What it holds |
|---|---|
| `src/Vitals.Core` | Field types, templates, record documents, validation, and the export document every format renders. No database or web code. |
| `src/Vitals.Data` | EF Core DbContext (with ASP.NET Core Identity), entities and domain services (systems and components, knowledge entries, reviews, links, templates, lookups, settings, user preferences, secret values, attachments, the audit log, search's change feed and documents, the dashboard, and reminders: their settings, planner and daily run, acknowledgements and log). |
| `src/Vitals.Search` | Search: attachments' text (PDF with PdfPig, Word, Excel and PowerPoint with the Open XML SDK) and the Lucene.NET index, its query, ranking and snippets. Lucene.NET is under the Apache License 2.0; its licence file also carries the notices of code it includes, among them one helper class (`LimitedConcurrencyLevelTaskScheduler`) under the Microsoft Limited Public License, which limits that code to Microsoft run-time technology such as .NET, which VITALS runs on (accepted on 2026-10-07). |
| `src/Vitals.Export` | The export renderers (HTML, PDF with PDFsharp and MigraDoc, Word with the Open XML SDK, Markdown, JSON) and the on-call summary's, the JSON export's schema, and the fonts HTML and PDF exports embed (SIL Open Font License, licences beside them). |
| `src/Vitals.Email` | Sending email through an SMTP relay (MailKit, MIT licence), and the reminder digest and test email in HTML and plain text. |
| `src/Vitals.Data.Sqlite`, `src/Vitals.Data.SqlServer` | Migrations for each database provider. |
| `src/Vitals.Api` | ASP.NET Core host: sign-in, roles, antiforgery, the HTTP endpoints, and the published Angular client. |
| `client/` | The Angular client. |
~~~~

In `docs/design-log.md`, replace:

~~~~markdown
- A panel that is asked for its next page asks for all four again (one request, about 20 ms).
- The API's tests count days from the real UTC date: run across midnight UTC they could fail.
- A preference changed less than 0.4 s before a reload is lost (as since 2a-1).
~~~~

with:

~~~~markdown
- A panel that is asked for its next page asks for all four again (one request, about 20 ms).
- The API's tests count days from the real UTC date: run across midnight UTC they could fail.
- A preference changed less than 0.4 s before a reload is lost (as since 2a-1).

## 2026-10-08: Sub-project 5b (reminders)

**Email goes through MailKit 4.18.1, pinned, in a small project of its own, `Vitals.Email`.** MailKit and MimeKit are under the MIT licence; they bring BouncyCastle.Cryptography 2.7.0 (MIT too). `IEmailSender` connects once and sends one message to one address at a time, so a refused address fails only its own digest; a relay's failure is said in plain words (what happened, what to do, and what the relay said, never a password), with whether it ends the connection. Tests use an in-process SMTP server on 127.0.0.1 and a fake sender; nothing in the tests or the end-to-end run can reach a real relay. *Why:* spec 5 section 3 ("MailKit (MIT, pinned) behind `IEmailSender`").

**The schedule is a daily time in the server's time zone, not a cron expression.** `Reminders:RunAt` (07:00 unless set) on the server's clock, every day. A run is due once today's time has passed and today's run hasn't happened, so a server that was down at the run time runs it when it starts; a day missed altogether isn't made up the next morning (that morning's run sends whatever is due by then). A run is named by the UTC day of its scheduled time, so servers agree on it whatever their zones, and a day never has two; a time a clock change skips is taken an hour later. *Why:* spec 5 asks for "a configurable schedule"; one email a day at a chosen time is what a digest needs, a time field is what the approved sample shows, and a cron expression would let an Administrator send several digests a day by mistake.

**One server runs each day's reminders, through a lease.** Every server runs the job, which looks once a minute. The first to insert the day's `ReminderRuns` row (unique by day) runs it, holding a five-minute lease that it renews every minute and inside the transaction that records the run's digests; another server takes over a run whose lease has lapsed, with a conditional update, so only one can. *Why:* spec 5 section 3 ("claims each daily run with a database lease (the bulk export pattern), so exactly one server runs it"); the review found that a run longer than its lease could be taken over while still sending, hence the heartbeat.

**Everything a run sends is recorded before it is sent, and nothing is sent twice.** A run first brings review dates up to date, then plans (a pure planner: what opens, closes, moves and is due, and to whom), and records in one transaction each person's digest, as rendered (subject, text and HTML), with its items marked as sent at their windows. Only then does it send: a digest is marked Sending just before it goes and Delivered or Failed after. A digest left Sending by a server that stopped is marked Unconfirmed and never sent again, as it may have arrived. A digest that failed is tried again at the next runs as the message it was (three tries in all, then Gave up); when the relay can't be reached, the run's digests wait, saying why, without a try counted against anyone. Before a digest goes, it is withdrawn if every item in it has since been acknowledged or closed; a digest still waiting when the person's next one is made is merged into it (Withdrawn, "merged"). *Why:* spec 5 section 3 ("a crashed run is taken over without double-sending"; "failures are recorded per digest and retried at the next run").

**Who gets reminders.** A record's owner and its internal support contacts with an email address, and for a component its system's too: only those two roles, so never an external or vendor contact; addresses are checked, lower-cased and taken once, the owner first. One digest a person a day, its items grouped by system. An item with nobody to send to stays due, so the first person added gets it. *Why:* spec 5 section 3; the review asked for an allowlist of roles, not a blocklist.

**Windows and repeats.** A date is due at the smallest window it has crossed (the windows, then the day itself) unless a reminder already went, or someone acknowledged it, at that window or a smaller one: a date first seen 20 days ahead gets one reminder (30 days), not two. A review is due once its date has passed, then every repeat until the record is reviewed. An item closes when its date is renewed or removed (in that save, by the person who saved), its record is reviewed (in the review) or archived, or its review date moves to today or later (the run closes these); a review date that moves but is still past keeps the item and its reminders. Windows are counted on UTC days, as the dashboard counts them. *Why:* spec 5 section 3 "5b"'s rules; the dashboard and the email must agree.

**Acknowledging.** Editors and Administrators acknowledge an item from the dashboard, the record's page or the email's link, with a required note of up to 500 characters: a date is quiet until its next window (after the day itself, until it is renewed), a review for one repeat. A date or review no reminder went for yet can be acknowledged too (its item opens then). Each acknowledgement keeps who, when and the note, and is audited (`ReminderAcknowledgement`); the dashboard's Recently updated doesn't count it as a change to the record. *Why:* spec 5 section 3 "5b".

**`POST reminders/acknowledge` instead of `POST reminders/{id}/acknowledge`.** The request names the record, what the reminder is about (`expiry` with its field and item, or `review`) and its date, as the dashboard and the record page know them. *Why:* a date can be acknowledged before any reminder went for it, when there is no reminder id yet; the spec's path assumed one. The other endpoints are the spec's: `GET records/{id}/reminders` (Readers), `GET reminders` (the log, Administrators), `GET` and `PUT settings/reminders` and `POST settings/reminders/test` (Administrators).

**The settings and the password.** The settings are stored as one `AppSettings` row (`Reminders`) and the windows where they always were (`ExpiryReminderWindows`); a change is audited as the rows change and needs the version read. The password has a row of its own, encrypted with AES-256-GCM under the secret values' active key and bound to its row (`vitals-setting-v1:Reminders:SmtpPassword`), never returned (only `passwordSet`), never logged, and recorded in the audit log as `{"password":{"redacted":true}}`. A saved password goes only to the relay it was saved for: a change to the host, port, security or user name needs it again (or its removal). A password in the configuration is used only when the host, port, security and user name are configured too, so the page can't point it at another server (otherwise it is ignored, and the page says so). Signing in needs STARTTLS or TLS. Settings under `Reminders` in the configuration win and are read-only on the page; a configured value that isn't valid is ignored and the page says so. Reminders can be turned on only with a relay, a sender's address and the public address. *Why:* spec 5 section 3; the design log's note that the SMTP password must be redacted before this sub-project.

**Send a test email** goes to the Administrator's own account address (none, and the page says how to add one), through the relay on the page, saved or not (with the saved password when the relay is the saved one), and is logged with who sent it. *Why:* the approved sample; it takes no address, so it can't be used to send mail anywhere else.

**Email links don't bypass sign-in.** Each item links to its record (`/systems/{id}` or `/components/{id}`) and its Acknowledge link adds `?acknowledge={reminder id}`; the link carries no token. Someone signed out signs in first and lands there; the record page then opens the dialog for an Editor, tells a Reader that only Editors can acknowledge reminders, and says when the reminder was acknowledged or closed meanwhile, isn't on this record, or the record is archived. *Why:* spec 5 section 3 ("opened by the email's link, after sign-in").

**The `Reminders` migration** adds `ReminderItems` (one open item per date or review, by a unique open key), `ReminderAcknowledgements`, `ReminderDeliveries` with `ReminderDeliveryItems`, and `ReminderRuns` (unique by day), for both providers. Digests and runs are kept for a year; items and acknowledgements stay with their records. *Why:* spec 5 section 3 (5a's migration already added `RecordContacts`).

**The screens.** The Acknowledge dialog (from the dashboard's Expiring soon and Needs review rows, and a record's Reminders section), each record's Reminders section and the plate's reminder tag, the Reminder settings page and the Reminders log page, from an Administrator's account menu, all loaded when first opened: the initial bundle is 548.92 kB, under its 550 kB budget, and each component's styles under 4 kB. The log is filtered and paged as a register is, its page size remembered (`pageSizes["reminders.log"]`). *Why:* the approved samples in `docs/design-samples/sub-project-5/`.

**Where the screens differ from the samples.** No organization name in the pages' text (it is only in the export theme). The settings page has no "See what a reminder email looks like" link. A system's footnote lists every component with how many reminders each has open. Times are in the reader's own time zone; the run time is the server's and says which zone. The log has one line per digest (with how many tries), not one per try. *Why:* what VITALS knows, and saying it accurately.

**An independent review read the plans and code as they were written,** with a security lens. Found and fixed: a saved password would have gone to a changed relay (now only to the relay it was saved for); signing in over plain text was allowed (now STARTTLS or TLS); subjects carried whole record names (now capped); a run's day was the server's local day (now the UTC day of its scheduled time); changing the windows didn't count as a settings change for the version; review items whose date moved were closed and reopened; recipients were found by leaving out external contacts rather than by taking owners and internal contacts; the log's address filter had no index; a relay's password could appear in a serialized relay; a run longer than its lease could be taken over while sending (now a heartbeat); digests held back by a relay problem were sent beside the next day's (now merged); a retry sent items acknowledged meanwhile (now withdrawn); the digests count could drift on takeover; moves were unconditional updates; job tests raced their background loops. In a third round, on the screens and the end-to-end tests: a password in the configuration went to whatever relay the page named (now only with the whole relay configured); the end-to-end run inherited the developer's own `Reminders__*` settings, which could have sent the sample data's digests through a real relay (now left out); the test's mail relay could stay open when signing in failed; an email's link to an archived record told an Editor only Editors could acknowledge (now it says the record is archived); two claims in these notes didn't match the code.

**Accepted for now (5b):**
- The log is filtered in memory from the period's rows (a year at most): fine for a department's volume, to be paged in the database if it grows.
- An Administrator can send test emails to their own address as often as the rate limit allows; each is logged.
- Every server must be in the same time zone, as the run time is the server's.
- A server on an older version, until stopped, neither sends nor closes reminders when a date is renewed (the next run closes them).
- Times shown to readers are in their own zone, the run time in the server's: across zones they read differently.
- A record's Reminders section shows everyone who can read it why a digest wasn't delivered, in the relay's words (which may name an internal host): it helps whoever fixes the record's contacts.
- The Acknowledge dialog on a record's page names the person by name among the recipients, not "you": the page doesn't know the person's address (the dashboard does).
~~~~

- [ ] **Step 2: Commit**

Commit, then check that nothing the task changed was left out:

~~~~bash
git add README.md docs/design-log.md
git commit -q -F - <<'EOF'
docs: README and design log for 5b: reminders, their settings, the job across servers, acknowledging, the log and the upgrade

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
test -z "$(git status --porcelain)" && echo "Nothing left to commit."
~~~~

Expected:

~~~~text
Nothing left to commit.
~~~~

---

## Sub-project 5b exit criteria

Run, with the ports you chose free:

~~~~bash
dotnet build Vitals.slnx 2>&1 | grep -E "Warn|Error\(" | sort -u
dotnet test Vitals.slnx --no-build 2>&1 | grep -oE "(Passed|Failed)!.*Total: +[0-9]+" | sort
(cd client && NO_COLOR=1 npm test 2>&1 | grep -E "^ +Tests " && npm run lint 2>&1 | grep -E "All files pass|error" && npm run check:api 2>&1 | tail -1 && npm run build 2>&1 | grep -E "Initial total|index.html|eval|WARNING")
(cd client && npm run e2e 2>&1 | grep -E "^ +[0-9]+ (passed|failed)" | sed -E "s/ \([0-9.]+m?s?\)//")
~~~~

Expected:

~~~~text
    0 Error(s)
    0 Warning(s)
Passed!  - Failed:     0, Passed:    30, Skipped:     0, Total:    30
Passed!  - Failed:     0, Passed:   112, Skipped:     0, Total:   112
Passed!  - Failed:     0, Passed:   191, Skipped:     0, Total:   191
Passed!  - Failed:     0, Passed:   578, Skipped:     0, Total:   578
Passed!  - Failed:     0, Passed:   907, Skipped:     0, Total:   907
Passed!  - Failed:     0, Passed:   908, Skipped:     0, Total:   908
      Tests  822 passed (822)
All files pass linting.
src/app/api/schema.d.ts matches the API.
                    | Initial total          | 548.92 kB |               123.09 kB
index.html has no inline scripts or event handlers.
No script uses eval or new Function.
  111 passed
~~~~

- `dotnet build` reports 0 warnings; the six .NET test projects pass with the counts above; the client's unit tests, lint, `check:api` and the build checks pass (no budget warning: the initial bundle stays under 550 kB, each component's styles under 4 kB); Playwright passes every test.
- With reminders on and a relay, the day's run sends each owner and internal contact one digest (HTML and plain text, as the sample), once, from one server; a refused address is tried again at the next run; Editors acknowledge from the dashboard, the record page and the email's link; the settings never show the password; axe finds nothing in light or dark.
- `dotnet build` and `dotnet test` still work without Node.js.
- No independent review round and no screenshot sign-off (Michael, 2026-10-05): these checks are the exit criteria. The plans' code was reviewed while it was written (Decision 112).
- [ ] `docs/design-log.md` has the 5b section (Task 16) and "Status at merge" below is filled in; then a "ready to merge" message with the PR link.

## Status at merge (recorded after execution)

- **Delivery:** `feature/5b-reminders` from main `74e4a22` (after 5a, PR #38), built by session vitals-3d from plans 1–3. The three plans are one pull request.
- **Final counts:** Email 30, Search 112, Export 191, Core 578, Data 910, Api 909, with 0 warnings. The client has 826 tests, lint is clean, and `check:api` and the build checks pass. Playwright passes 112 tests. The initial bundle is 548.95 kB of the 550 kB budget, and the preview is its own 6.39 kB lazy chunk.
- **Divergences:** plans 1–3 were built as written. One task was added at Michael's request: the reminder email preview ("See what a reminder email looks like").
  - **The endpoint:** `GET reminders/preview`, for Administrators. It builds the digest the signed-in Administrator would get, or a labelled example, and never sends anything.
  - **The page:** it shows the HTML in an `<iframe sandbox="">` and the plain text beside it.
  - **How the frame is filled:** its content is set directly rather than through an Angular binding. The sanitizer strips the email's inline styles, and `DomSanitizer` would push the bundle over budget. The HTML comes from VITALS's own escaping renderer, and the frame has no permissions.
  - **Accessibility checks:** axe skips the frame and checks the email's HTML on its own page.
  - **Links:** until a public address is set, the preview's links start with `https://vitals.example.org`.
- **Michael's decisions applied (2026-10-08):** a daily time in the server's time zone (no cron); the test email goes only to the Administrator's own address; 3 tries and a year of log; the email preview added. The other "For Michael" items were built as the plans decided.
- **Reviews:** none beyond the review while the plans were written, as Michael chose on 2026-10-05.

## Next: sub-project 6 (SSO, role refinement, audit history)

Sub-project 6 is single sign-on with Entra ID (`Auth:Mode` `Sso` and `Hybrid`), role refinement, and the audit history view (the foundation spec's table).

- **For 6:**
  - Reminder emails link to records with no token; a signed-out person signs in first and lands on the link. Single sign-on must keep that round trip (the sign-in's `returnUrl`), including `?acknowledge=`.
  - Only mine and the test email use the account's email address, set today through the users API; single sign-on should fill it from the identity provider.
  - Acknowledgements are audited as `ReminderAcknowledgement`, and the Reminders settings as `AppSetting` rows with the password redacted: the audit history view should show both, never a password.
  - Acknowledging needs the Editor role; a refined role model should say who may acknowledge, and who may set reminders up (Administrators today).
- **For Michael:**
  - **The schedule** is a daily time in the server's time zone (07:00 unless set), not a cron expression: one digest a day, as the sample. Every server must be in the same time zone. Keep it?
  - **Acknowledging is `POST reminders/acknowledge`** (the record and the date), not the spec's `reminders/{id}/acknowledge`, because a date can be acknowledged before any reminder went for it. Accept the change to the spec?
  - **The test email goes only to the Administrator's own account address**, so it can't send mail anywhere else; the development administrator has none until one is set through the users API (the page says so). Keep it, or let the page name an address?
  - **Retries:** a digest that isn't delivered is tried at the next two runs (three tries in all), then given up and shown in the log. Enough?
  - **Retention:** digests and runs are kept for a year (the log's longest range); acknowledgements and items stay with their records. Keep a year?
  - **Times** on the pages are the reader's own; the run time is the server's and says its zone. Keep it, or show everything in the server's zone?
  - **No "See what a reminder email looks like"** on the settings page (the sample has the link). Add a preview later?
  - **The log has one line per digest** with its tries, not one per try as the sample shows. Keep it?
  - **External contacts never get reminders**, even with an address. That is spec 5's rule; say if a contact type should.
