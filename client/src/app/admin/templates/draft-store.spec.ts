import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { renameSection } from './draft-model';
import { DraftStore, SAVE_DELAY_MS } from './draft-store';
import { editorOf, V3 } from './testing';

describe('DraftStore', () => {
  let http: HttpTestingController;
  let store: DraftStore;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), DraftStore] });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(DraftStore);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  const url = `/api/v1/templates/${editorOf().template.id}/draft`;

  async function load(editor = editorOf()): Promise<void> {
    const loading = store.load(editor.template.id);
    http.expectOne(url).flush(editor);
    await loading;
  }

  /** Lets the draft's save go, and answers it. */
  async function saved(answer: object): Promise<Record<string, unknown>> {
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    const request = http.expectOne({ method: 'PUT', url });
    const body = request.request.body as Record<string, unknown>;
    request.flush(answer);
    await vi.advanceTimersByTimeAsync(0);
    return body;
  }

  it('reads the draft, and saves each change a moment later with the stamp it read', async () => {
    await load();
    expect(store.state()).toBe('saved');
    expect(store.model().sections.map((s) => s.title)).toEqual(['Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract']);

    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    expect(store.state()).toBe('pending');
    expect(store.unsaved()).toBe(true);
    const body = await saved(editorOf({ stamp: 'stamp-2', problems: [{ path: 'fields[6].settings.min', message: 'The minimum must not be greater than the maximum.' }] }));

    expect(body).toMatchObject({ concurrencyStamp: 'stamp-1', baseVersion: 3 });
    expect((body['sections'] as { title: string }[])[3]!.title).toBe('Supplier');
    expect(store.state()).toBe('saved');
    expect(store.editor()!.draft!.concurrencyStamp).toBe('stamp-2');
    expect(store.problems()).toEqual([{ section: null, field: 'f:licenseCount', at: 'settings.min', message: 'The minimum must not be greater than the maximum.' }]);
    expect(store.model().sections[3]!.title).toBe('Supplier');
  });

  it('starts a draft from the version on show when there is none', async () => {
    await load(editorOf({ draft: null }));
    expect(store.state()).toBe('none');
    expect(store.editable()).toBe(false);
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    expect(store.model().sections[3]!.title).toBe('Vendor');

    const starting = store.start();
    const request = http.expectOne({ method: 'PUT', url });
    expect(request.request.body).toMatchObject({ concurrencyStamp: null, baseVersion: 3 });
    expect((request.request.body as { fields: unknown[] }).fields).toHaveLength(V3.fields.length);
    request.flush(editorOf());
    await starting;

    expect(store.state()).toBe('saved');
    expect(store.editable()).toBe(true);
  });

  it('keeps the changes when someone else saved first, and reloads theirs', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    http
      .expectOne({ method: 'PUT', url })
      .flush({ title: 'Sam Whitaker changed this draft since you read it…', currentConcurrencyStamp: 'stamp-9' }, { status: 409, statusText: 'Conflict' });
    await vi.advanceTimersByTimeAsync(0);
    http.expectOne({ method: 'GET', url }).flush(editorOf({ stamp: 'stamp-9' }));
    await vi.advanceTimersByTimeAsync(0);

    expect(store.state()).toBe('conflict');
    expect(store.unsaved()).toBe(true);
    expect(store.theirs()!.draft!.concurrencyStamp).toBe('stamp-9');
    expect(store.model().sections[3]!.title).toBe('Supplier');
    store.change(renameSection(store.model(), 'vendor', 'Suppliers'));
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);

    await store.reload();
    expect(store.state()).toBe('saved');
    expect(store.model().sections[3]!.title).toBe('Vendor');
    expect(store.editor()!.draft!.concurrencyStamp).toBe('stamp-9');
  });

  it('says when the draft was published or discarded meanwhile, and when a save fails', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    http.expectOne({ method: 'PUT', url }).flush(null, { status: 0, statusText: 'Unknown Error' });
    await vi.advanceTimersByTimeAsync(0);
    expect(store.state()).toBe('failed');
    expect(store.failure()).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');

    store.retry();
    http.expectOne({ method: 'PUT', url }).flush({ title: 'This draft was published or discarded meanwhile.' }, { status: 409, statusText: 'Conflict' });
    await vi.advanceTimersByTimeAsync(0);
    expect(store.state()).toBe('gone');
    expect(store.failure()).toBe('This draft was published or discarded meanwhile.');
    expect(store.editable()).toBe(false);
  });

  it('says why a draft couldn’t start, leaving nothing unsaved', async () => {
    await load(editorOf({ draft: null }));

    const starting = store.start();
    http.expectOne({ method: 'PUT', url }).flush({ title: 'This template is archived. Restore it before changing it.' }, { status: 409, statusText: 'Conflict' });
    await starting;
    expect(store.state()).toBe('gone');

    await load(editorOf({ draft: null }));
    const again = store.start();
    http.expectOne({ method: 'PUT', url }).flush(null, { status: 0, statusText: 'Unknown Error' });
    await again;
    expect(store.state()).toBe('none');
    expect(store.unsaved()).toBe(false);
    expect(store.failure()).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');
  });

  it('takes a new name without touching the draft, and forgets a discarded one', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));

    store.retitle({ ...editorOf().template, name: 'Vendor-run System', description: null, updatedAt: '2026-10-03T14:31:00Z', updatedBy: 'Marcus Lee' });
    expect(store.editor()!.template.name).toBe('Vendor-run System');
    expect(store.model().sections[3]!.title).toBe('Supplier');
    expect(store.state()).toBe('pending');

    store.forget();
    await vi.advanceTimersByTimeAsync(SAVE_DELAY_MS);
    expect(store.unsaved()).toBe(false);
  });

  it('saves at once when asked to flush, one save at a time', async () => {
    await load();
    store.change(renameSection(store.model(), 'vendor', 'Supplier'));
    const flushing = store.flush();
    const first = http.expectOne({ method: 'PUT', url });
    store.change(renameSection(store.model(), 'vendor', 'Suppliers'));
    first.flush(editorOf({ stamp: 'stamp-2' }));
    await vi.advanceTimersByTimeAsync(0);
    await flushing;
    expect(store.state()).toBe('pending');

    const body = await saved(editorOf({ stamp: 'stamp-3' }));
    expect(body['concurrencyStamp']).toBe('stamp-2');
    expect(store.state()).toBe('saved');
  });
});
