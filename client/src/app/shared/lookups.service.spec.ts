import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LookupsService } from './lookups.service';

const environments = {
  category: 'Environment',
  values: [
    { code: 'Production', label: 'Production', sortOrder: 30, isActive: true, reviewCycleDays: null, inverseLabel: null },
    { code: 'Development', label: 'Development', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: null },
  ],
  version: 1,
};

describe('LookupsService', () => {
  let lookups: LookupsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    lookups = TestBed.inject(LookupsService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => http.verify());

  /** Answers the four list requests: Environment as given, the others as failures or empty lists. */
  async function answer(environment: object | null, status = 200): Promise<void> {
    for (const category of ['SystemType', 'SystemClass', 'LinkType']) {
      http.expectOne(`/api/v1/lookups/${category}`).flush({ category, values: [], version: 1 });
    }

    const request = http.expectOne('/api/v1/lookups/Environment');
    if (status === 200) {
      request.flush(environment);
    } else {
      request.flush(null, { status, statusText: 'Error' });
    }

    await TestBed.inject(ApplicationRef).whenStable();
  }

  it('reads the lists once, sorted, and gives labels by code ignoring case', async () => {
    expect(lookups.values('Environment')).toEqual([]);
    await answer(environments);

    expect(lookups.values('Environment').map((v) => v.code)).toEqual(['Development', 'Production']);
    expect(lookups.label('Environment', 'production')).toBe('Production');
    expect(lookups.find('Environment', 'DEVELOPMENT')?.sortOrder).toBe(10);
    expect(lookups.label('Environment', 'Retired')).toBe('Retired');
  });

  it('gives codes as labels when a list can’t be read', async () => {
    await answer(null, 500);

    expect(lookups.values('Environment')).toEqual([]);
    expect(lookups.label('Environment', 'Production')).toBe('Production');
  });

  it('reads only the lists that failed when told to reload, and then has their labels', async () => {
    await answer(null, 500);
    expect(lookups.failed()).toBe(true);

    lookups.reload();
    TestBed.tick();
    http.expectOne('/api/v1/lookups/Environment').flush(environments);
    await TestBed.inject(ApplicationRef).whenStable();

    http.expectNone((request) => request.url !== '/api/v1/lookups/Environment');
    expect(lookups.failed()).toBe(false);
    expect(lookups.label('Environment', 'production')).toBe('Production');
  });

  it('does nothing when told to reload after every list was read', async () => {
    await answer(environments);

    lookups.reload();
    TestBed.tick();

    expect(lookups.failed()).toBe(false);
    http.expectNone(() => true);
  });

  it('reads one list again when told it changed', async () => {
    await answer(environments);

    lookups.refresh('Environment');
    TestBed.tick();
    http.expectOne('/api/v1/lookups/Environment').flush({ ...environments, values: [{ ...environments.values[0]!, label: 'Live' }], version: 2 });
    await TestBed.inject(ApplicationRef).whenStable();

    http.expectNone(() => true);
    expect(lookups.label('Environment', 'Production')).toBe('Live');
  });
});
