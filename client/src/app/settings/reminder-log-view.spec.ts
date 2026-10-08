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
