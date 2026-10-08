import {
  acknowledgeWords,
  fieldReminderLine,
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
import { CERT_ITEM, TODAY, acknowledgedEvent, delivered, harborReminders, harborTls, renewedSecret, sent } from './testing';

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
    expect(historyOf(reminder, [], '07:00', false).at(-1)!.text).toBe('Reminders are off, so nothing goes until an Administrator turns them on.');
  });
});

describe('the record plate’s tag', () => {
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
