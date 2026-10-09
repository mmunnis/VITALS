import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { RecordNames } from './record-names.service';

const id = '0199b1a0-0000-7000-8000-000000000a01';
const marcus: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader'] };

describe('RecordNames', () => {
  const user = signal<MeResponse | null>(marcus);
  let names: RecordNames;
  let http: HttpTestingController;

  beforeEach(() => {
    user.set(marcus);
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: AuthService, useValue: { user } }],
    });
    names = TestBed.inject(RecordNames);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => http.verify());

  it('finds a system by its id, once per id', async () => {
    const first = names.find(id);
    http.expectOne(`/api/v1/systems/${id}`).flush({ id, name: 'Harbor HR', kind: 'system' });

    expect(await first).toEqual({ id, name: 'Harbor HR', kind: 'system' });
    expect(await names.find(id)).toEqual({ id, name: 'Harbor HR', kind: 'system' });
    http.expectNone(`/api/v1/systems/${id}`);
  });

  it('asks again as a component when it is not a system', async () => {
    const found = names.find(id);
    http.expectOne(`/api/v1/systems/${id}`).flush(null, { status: 404, statusText: 'Not Found' });
    await vi.waitFor(() => http.expectOne(`/api/v1/components/${id}`).flush({ id, name: 'Payroll feed', kind: 'component' }));

    expect(await found).toEqual({ id, name: 'Payroll feed', kind: 'component' });
  });

  it('knows nothing of an id that is not a GUID and sends no request for it', async () => {
    expect(await names.find('../auth/logout')).toBeNull();
    expect(await names.find('not-a-guid')).toBeNull();
    expect(await names.find('')).toBeNull();

    http.expectNone(() => true);
  });

  it('forgets what it found at sign-out, so the next user asks again', async () => {
    const first = names.find(id);
    http.expectOne(`/api/v1/systems/${id}`).flush({ id, name: 'Harbor HR', kind: 'system' });
    await first;

    user.set(null);
    TestBed.tick();
    user.set(marcus);
    TestBed.tick();
    const again = names.find(id);

    http.expectOne(`/api/v1/systems/${id}`).flush(null, { status: 404, statusText: 'Not Found' });
    await vi.waitFor(() => http.expectOne(`/api/v1/components/${id}`).flush(null, { status: 404, statusText: 'Not Found' }));
    expect(await again).toBeNull();
  });
});
