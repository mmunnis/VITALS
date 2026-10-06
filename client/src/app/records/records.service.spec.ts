import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SecretsService } from '../fields/secrets.service';
import { RecordsService } from './records.service';
import { feed, harbor } from './testing';

describe('RecordsService and storing secret values', () => {
  let http: HttpTestingController;
  let records: RecordsService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    records = TestBed.inject(RecordsService);
  });

  afterEach(() => http.verify());

  it('sends each write to its endpoint', async () => {
    const saved = records.update('component', 'c/1', { name: 'x' } as never);
    const put = http.expectOne('/api/v1/components/c%2F1');
    expect(put.request.method).toBe('PUT');
    put.flush(feed());
    expect((await saved).name).toBe('Payroll export feed');

    const created = records.createComponent('sys-1', { name: 'Benefits carrier feed', templateId: 't' });
    const post = http.expectOne('/api/v1/systems/sys-1/components');
    expect(post.request.method).toBe('POST');
    post.flush(feed());
    await created;

    const archived = records.archive('system', 'sys-1');
    const remove = http.expectOne('/api/v1/systems/sys-1');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(harbor({ isArchived: true }));
    expect((await archived).isArchived).toBe(true);

    const restored = records.restore('sys-1');
    http.expectOne({ method: 'POST', url: '/api/v1/records/sys-1/restore' }).flush(harbor());
    await restored;

    const upgraded = records.upgradeTemplate('sys-1', 'stamp-1');
    const upgrade = http.expectOne({ method: 'POST', url: '/api/v1/records/sys-1/upgrade-template' });
    expect(upgrade.request.body).toEqual({ concurrencyStamp: 'stamp-1' });
    upgrade.flush({ record: harbor(), errors: {} });
    expect((await upgraded).errors).toEqual({});
  });

  it('stores a secret’s new value under its field and id', async () => {
    const stored = TestBed.inject(SecretsService).store('rec-1', 'secrets', 'a1', 'n3w');
    const put = http.expectOne({ method: 'PUT', url: '/api/v1/records/rec-1/secrets/secrets/a1' });
    expect(put.request.body).toEqual({ value: 'n3w' });
    put.flush(null, { status: 204, statusText: 'No Content' });
    await stored;
  });
});
