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
