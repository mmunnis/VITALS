import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { OrganizationService } from './organization.service';

describe('OrganizationService', () => {
  let organization: OrganizationService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    organization = TestBed.inject(OrganizationService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => http.verify());

  it('reads the name once, without signing in', async () => {
    http.expectOne({ method: 'GET', url: '/api/v1/organization' }).flush({ name: 'Riverton County IT' });
    await TestBed.inject(ApplicationRef).whenStable();

    expect(organization.name()).toBe('Riverton County IT');
    http.expectNone('/api/v1/organization');
  });

  it('has no name when Settings has none or it can’t be read', async () => {
    http.expectOne('/api/v1/organization').flush(null, { status: 500, statusText: 'Error' });
    await TestBed.inject(ApplicationRef).whenStable();

    expect(organization.name()).toBeNull();
  });

  it('shows a name the Settings page saved at once', async () => {
    http.expectOne('/api/v1/organization').flush({ name: null });
    await TestBed.inject(ApplicationRef).whenStable();

    organization.saved('Riverton County IT');

    expect(organization.name()).toBe('Riverton County IT');
  });
});
