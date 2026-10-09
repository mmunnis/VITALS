import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { Attachment, MeResponse } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { FIXED_UPLOAD_LIMITS } from '../testing';
import { UploadQueue } from './uploads';

const RECORD = 'rec-1';
const file = (name: string, size = 1000) => new File([new Uint8Array(size)], name);
const attachment = (name: string): Attachment => ({ id: `a-${name}`, recordId: RECORD, fileName: name, contentType: 'application/pdf', sizeBytes: 1000, sha256: 'x', inline: false, uploadedAt: '2026-10-03T12:00:00Z', uploadedBy: 'Marcus Lee', available: true });

describe('the upload queue', () => {
  let http: HttpTestingController;
  let queue: UploadQueue;
  const user = signal<MeResponse | null>({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });

  beforeEach(() => {
    user.set({ id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] });
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), FIXED_UPLOAD_LIMITS, { provide: AuthService, useValue: { user } }],
    });
    http = TestBed.inject(HttpTestingController);
    queue = TestBed.inject(UploadQueue);
  });

  afterEach(() => http.verify());

  const posts = () => http.match({ method: 'POST', url: `/api/v1/records/${RECORD}/attachments` });

  it('sends two files at a time, each as one part named file, and the rest when one finishes', () => {
    queue.add(RECORD, [file('a.pdf'), file('b.pdf'), file('c.pdf')]);
    const first = posts();

    expect(first).toHaveLength(2);
    expect((first[0]!.request.body as FormData).get('file')).toBeInstanceOf(File);
    expect(queue.uploads().map((u) => u.state)).toEqual(['up', 'up', 'waiting']);

    first[0]!.flush(attachment('a.pdf'));
    expect(queue.uploads().map((u) => u.state)).toEqual(['done', 'up', 'up']);
    first[1]!.flush(attachment('b.pdf'));
    posts().forEach((request) => request.flush(attachment('c.pdf')));
    expect(queue.counts()).toEqual({ done: 3, up: 0, waiting: 0, refused: 0, stopped: 0 });
  });

  it('follows each file’s progress', () => {
    queue.add(RECORD, [file('a.pdf', 9800)]);
    const [request] = posts();
    request!.event({ type: HttpEventType.UploadProgress, loaded: 4900, total: 9800 });

    expect(queue.uploads()[0]).toMatchObject({ state: 'up', loaded: 4900, total: 9800 });
    request!.flush(attachment('a.pdf'));
  });

  it('refuses a file the limits rule out without sending it', () => {
    queue.add(RECORD, [file('harbor-network.svg'), file('a.pdf')]);

    expect(queue.uploads().map((u) => [u.state, u.problem?.title ?? null])).toEqual([['refused', 'SVG files aren’t allowed.'], ['up', null]]);
    const sent = posts();
    expect(sent).toHaveLength(1);
    sent[0]!.flush(attachment('a.pdf'));
  });

  it('stops a file the network lost, and sends it again from the beginning', () => {
    queue.add(RECORD, [file('a.pdf')]);
    posts()[0]!.error(new ProgressEvent('error'));

    expect(queue.uploads()[0]).toMatchObject({ state: 'stopped', problem: { title: 'VITALS couldn’t reach the server. The file wasn’t saved.' } });
    queue.retry(queue.uploads()[0]!.id);
    expect(queue.uploads()[0]!.state).toBe('up');
    posts()[0]!.flush(attachment('a.pdf'));
  });

  it('cancels a file on its way, and tells listeners of each file that arrived', () => {
    const arrived = vi.fn();
    queue.onAdded(arrived);
    queue.add(RECORD, [file('a.pdf'), file('b.pdf')], 'runbooks');
    const [a, b] = posts();

    queue.cancel(queue.uploads()[0]!.id);
    expect(a!.cancelled).toBe(true);
    b!.flush(attachment('b.pdf'));

    expect(arrived).toHaveBeenCalledWith(expect.objectContaining({ target: 'runbooks', attachment: attachment('b.pdf') }));
    expect(queue.uploads().map((u) => u.file.name)).toEqual(['b.pdf']);
    queue.clear();
    expect(queue.uploads()).toEqual([]);
  });

  it('stops a file whose success came without what the server saved, to be sent again', () => {
    queue.add(RECORD, [file('a.pdf')]);
    posts()[0]!.flush(null);

    expect(queue.uploads()[0]).toMatchObject({ state: 'stopped', problem: { title: 'The server didn’t say what it saved.' } });
  });

  it('clears only the files a list names', () => {
    queue.add(RECORD, [file('a.svg'), file('b.svg')]);
    const [a] = queue.uploads();

    queue.clear([a!.id]);

    expect(queue.uploads().map((u) => u.file.name)).toEqual(['b.svg']);
  });

  it('stops every file and empties the list at sign-out', () => {
    queue.add(RECORD, [file('a.pdf'), file('b.pdf'), file('c.pdf')]);
    const sent = posts();

    user.set(null);
    TestBed.tick();

    expect(sent.every((request) => request.cancelled)).toBe(true);
    expect(queue.uploads()).toEqual([]);
  });

  it('asks before VITALS is left while files are on their way, and ignores a file dropped where nothing takes files', () => {
    const leave = () => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    expect(leave()).toBe(false);

    queue.add(RECORD, [file('a.pdf')]);
    expect(leave()).toBe(true);
    posts()[0]!.flush(attachment('a.pdf'));
    expect(leave()).toBe(false);

    const drop = new Event('drop', { cancelable: true });
    Object.defineProperty(drop, 'dataTransfer', { value: { types: ['Files'] } });
    window.dispatchEvent(drop);
    expect(drop.defaultPrevented).toBe(true);
  });
});
