import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { entry } from '../records/testing';
import { KnowledgeEntryLink } from './knowledge-entry-link';

@Component({ template: '<h1>Record</h1>' })
class RecordStub {}

describe('KnowledgeEntryLink', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(
          [
            { path: 'knowledge/:id', component: KnowledgeEntryLink },
            { path: 'systems/:id', component: RecordStub },
            { path: 'components/:id', component: RecordStub },
          ],
          withComponentInputBinding(),
        ),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  it('opens the entry on its record’s page, in place of its own address', async () => {
    void harness.navigateByUrl('/knowledge/kb-id-31');
    await vi.waitFor(() => http.expectOne('/api/v1/knowledge-entries/kb-id-31').flush(entry(31, 'Payroll export fails', 'feed', 'Payroll export feed')), { interval: 1 });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/components/feed#kb-0031');
  });

  it('opens an entry on a system on the system’s page', async () => {
    void harness.navigateByUrl('/knowledge/kb-id-19');
    await vi.waitFor(() => http.expectOne('/api/v1/knowledge-entries/kb-id-19').flush(entry(19, 'Benefits page loads blank')), { interval: 1 });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toMatch(/^\/systems\/[^#]+#kb-0019$/);
  });

  it('says when the entry doesn’t exist', async () => {
    void harness.navigateByUrl('/knowledge/kb-gone');
    await vi.waitFor(() => http.expectOne('/api/v1/knowledge-entries/kb-gone').flush({ title: 'This knowledge entry does not exist.' }, { status: 404, statusText: 'Not Found' }), { interval: 1 });
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement!;

    expect(page.querySelector('h1[data-focus]')?.textContent).toBe('This knowledge entry doesn’t exist or was deleted');
    expect(page.querySelector('a.btn')?.getAttribute('href')).toBe('/knowledge');
  });
});
