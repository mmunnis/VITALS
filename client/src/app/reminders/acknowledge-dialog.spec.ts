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
