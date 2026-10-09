import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Downloads, type ExportedFile } from '../records/export.service';
import { ToastService } from '../shared/toast.service';
import { BULK_POLL_MS, BulkExports, ordinal, stoppedText } from './bulk-export.service';
import { READY, WAITING, bulkJob } from './testing';

describe('BulkExports', () => {
  let http: HttpTestingController;
  const toasts: string[] = [];
  const saved: ExportedFile[] = [];
  const reader: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader'] };
  const user = signal<MeResponse | null>(reader);

  beforeEach(() => {
    toasts.length = 0;
    saved.length = 0;
    user.set(reader);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BULK_POLL_MS, useValue: 0 },
        { provide: AuthService, useValue: { user } },
        { provide: ToastService, useValue: { show: (text: string) => toasts.push(text) } },
        { provide: Downloads, useValue: { save: (file: ExportedFile) => saved.push(file) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Lets answers settle and the poll's timer run. */
  const tick = (ms = 5) => new Promise((resolve) => setTimeout(resolve, ms));

  /** The service following a running job, read as the newest. */
  async function following() {
    const bulk = TestBed.inject(BulkExports);
    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob() });
    await read;
    await tick();
    return bulk;
  }

  it('names a place in line', () => {
    expect([1, 2, 3, 4, 11, 12, 13, 21, 22, 103].map(ordinal)).toEqual(['1st', '2nd', '3rd', '4th', '11th', '12th', '13th', '21st', '22nd', '103rd']);
  });

  it('asks for the chosen systems, and follows the export while it waits and runs until it is ready', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('pdf', ['id-1', 'id-2', 'id-3']);
    const request = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(request.request.body).toEqual({ format: 'pdf', systemIds: ['id-1', 'id-2', 'id-3'] });
    request.flush(bulkJob({ ...WAITING, format: 'pdf' }));
    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-1', state: 'waiting' }), active: false });

    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ ...WAITING, placeInLine: 2 }));
    await tick();
    expect(bulk.job()?.placeInLine).toBe(2);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ ...WAITING, state: 'running', placeInLine: null, total: 3, done: 1 }));
    await tick();
    expect(bulk.job()?.done).toBe(1);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ ...READY, chosenCount: 3 }));
    await tick();

    expect(bulk.job()?.state).toBe('ready');
    expect(toasts).toEqual(['Your bulk export is ready: vitals-export-2026-10-03.zip. Download it from the Systems list.']);
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('asks for every system with the archived choice', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('md', null, true);
    const request = http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' });
    expect(request.request.body).toEqual({ format: 'md', includeArchived: true });
    request.flush(bulkJob({ state: 'failed', failedBecause: 'start' }));

    expect((await started).active).toBe(false);
  });

  it('says when it stopped, unless the dialog is open and says so itself', async () => {
    const bulk = await following();
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ state: 'failed', failedBecause: 'system', current: 'Grants Tracker' }));
    await tick();
    expect(toasts).toEqual(['Your bulk export stopped at Grants Tracker. Start it again from the Systems list.']);
    expect(stoppedText(bulkJob({ state: 'failed', failedBecause: 'size', current: 'Permit Portal' }))).toBe('Your bulk export stopped at Permit Portal: its .zip grew too large. Export fewer systems at a time.');

    const release = bulk.watch();
    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2' }) });
    await read;
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-2').flush(bulkJob({ id: 'job-2', ...READY }));
    await tick();
    release();

    expect(toasts).toHaveLength(1);
  });

  it('comes back with the person’s own export when it is already under way', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('html', ['id-1']);
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'You already have a bulk export waiting or running.' }, { status: 409, statusText: 'Conflict' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2', ...WAITING }) });

    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-2' }), active: true });
    expect(bulk.job()?.id).toBe('job-2');
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-2').flush(bulkJob({ id: 'job-2', state: 'failed', failedBecause: 'system' }));
  });

  it('asks once more when the export that was under way finished meanwhile', async () => {
    const bulk = TestBed.inject(BulkExports);

    const started = bulk.start('html', ['id-1']);
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush({ title: 'You already have a bulk export waiting or running.' }, { status: 409, statusText: 'Conflict' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ id: 'job-2', ...READY, expiresAt: '2999-01-01T00:00:00Z' }) });
    await tick();
    http.expectOne({ method: 'POST', url: '/api/v1/exports/bulk' }).flush(bulkJob({ id: 'job-3', ...WAITING }));

    expect(await started).toEqual({ job: expect.objectContaining({ id: 'job-3' }), active: false });
    expect(bulk.job()?.id).toBe('job-3');
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-3').flush(bulkJob({ id: 'job-3', state: 'failed', failedBecause: 'start' }));
  });

  it('reads the newest job when the server no longer knows the one it follows', async () => {
    const bulk = await following();

    http.expectOne('/api/v1/exports/bulk/job-1').flush({ title: 'This bulk export doesn’t exist.' }, { status: 404, statusText: 'Not Found' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: null });
    await tick();

    expect(bulk.job()).toBeNull();
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('reads a ready file again once its day is up', async () => {
    const bulk = TestBed.inject(BulkExports);
    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, expiresAt: new Date(Date.now() - 1000).toISOString() }) });
    await read;

    await tick(1100);
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, state: 'removed', removedBecause: 'expired' }) });
    await tick();

    expect(bulk.job()?.removedBecause).toBe('expired');
  });

  it('asks again after failures, and stops when it may no longer ask', async () => {
    const bulk = await following();

    http.expectOne('/api/v1/exports/bulk/job-1').error(new ProgressEvent('error'));
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush({ title: 'Oops' }, { status: 503, statusText: 'Unavailable' });
    await tick();
    http.expectOne('/api/v1/exports/bulk/job-1').flush({ title: 'Forbidden' }, { status: 403, statusText: 'Forbidden' });
    await tick();

    http.expectNone('/api/v1/exports/bulk/job-1');
    expect(bulk.job()?.state).toBe('running');
  });

  it('takes no answer older than one it has already taken', async () => {
    const bulk = await following();
    const poll = http.expectOne('/api/v1/exports/bulk/job-1');

    const read = bulk.refresh();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ done: 9 }) });
    await read;
    poll.flush(bulkJob({ done: 8 }));
    await tick();

    expect(bulk.job()?.done).toBe(9);
    http.expectOne('/api/v1/exports/bulk/job-1').flush(bulkJob({ state: 'failed', failedBecause: 'storage', current: null }));
  });

  it('forgets the job when the person signs out', async () => {
    const bulk = await following();
    const poll = http.expectOne('/api/v1/exports/bulk/job-1');

    user.set(null);
    TestBed.tick();
    poll.flush(bulkJob({ done: 8 }));
    await tick();

    expect(bulk.job()).toBeNull();
    http.expectNone('/api/v1/exports/bulk/job-1');
  });

  it('downloads the .zip under the API’s name and reads the job again', async () => {
    const bulk = TestBed.inject(BulkExports);

    const downloaded = bulk.download(bulkJob(READY));
    const file = http.expectOne('/api/v1/exports/bulk/job-1/file');
    expect(file.request.responseType).toBe('blob');
    file.flush(new Blob(['zip']), { headers: { 'Content-Disposition': "attachment; filename*=UTF-8''vitals-export-2026-10-03.zip" } });
    await tick();
    http.expectOne('/api/v1/exports/bulk/latest').flush({ job: bulkJob({ ...READY, state: 'removed', removedBecause: 'downloaded' }) });

    expect(await downloaded).toBe('vitals-export-2026-10-03.zip');
    expect(saved.map((f) => [f.fileName, f.blob.size])).toEqual([['vitals-export-2026-10-03.zip', 3]]);
    expect(bulk.job()?.removedBecause).toBe('downloaded');
  });
});
