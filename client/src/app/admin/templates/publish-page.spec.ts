import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateReview } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { Handover } from '../../shared/handover';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { PublishPage } from './publish-page';
import { REVIEW_BASE, REVIEW_DRAFT, SAMS_V4, registerItem, reviewOf } from './testing';

describe('PublishPage', () => {
  const show = vi.fn();
  let http: HttpTestingController;
  const id = reviewOf().template.id;
  const url = `/api/v1/templates/${id}/draft`;
  const LABELS: Readonly<Record<string, string>> = { 'depends-on': 'Depends on', 'integrates-with': 'Integrates with' };

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user: signal<MeResponse | null>(MARCUS) } },
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: () => [], label: (_category: string, code: string) => LABELS[code] ?? code } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(fixture: ComponentFixture<unknown>): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
    await fixture.whenStable();
  }

  async function render(review: TemplateReview = reviewOf()) {
    const fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(review);
    await settle(fixture);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const tables = (page: HTMLElement) => [...page.querySelectorAll('app-change-table')].map((t) => words(t.querySelector('.rsec__head')));

  it('shows the change notice: what the draft adds, removes and changes, and what each does to the systems', async () => {
    const { page } = await render();

    expect(words(page.querySelector('nav'))).toBe('Administration › Templates › Vended System Administrators only');
    expect(words(page.querySelector('.plate__strip'))).toBe('VITALS · Template change notice Vended System · draft by Marcus Lee, started Oct 1 from v3');
    expect(words(page.querySelector('.ecn__title'))).toBe(
      'Vended System · template for systems Review and publish What version 4 changes, compared with version 3. Publishing makes it the version new Vended Systems start from. The 7 systems already made with it stay as they are until each one’s editor accepts the update.',
    );
    expect([...page.querySelectorAll('.ecn__grid .cell')].map((c) => words(c))).toEqual([
      'Fields added 4 2 in a new section, Operations',
      'Fields removed 1 2 systems have a value; they keep it',
      'Fields changed 4 1 renamed, 1 moved, 3 with new settings',
      'Systems offered it 7 5 on v3, 2 on v2',
    ]);
    expect(words(page.querySelector('.lossless strong'))).toBe('No system loses a value.');
    expect(tables(page)).toEqual(['Fields added 4 New section Operations, after License and contract', 'Fields removed 1', 'Fields changed 4']);
    expect([...page.querySelectorAll('#h-added')].length).toBe(1);
    const added = page.querySelectorAll('app-change-table')[0]!;
    expect([...added.querySelectorAll('thead th')].map((th) => words(th))).toEqual(['Change', 'Field in version 4', 'What the 7 systems get']);
    expect(words(added.querySelectorAll('tbody tr')[2])).toBe(
      '+ Added Maintenance window TXT Operations · pinned · up to 120 characters Takes over Harbor HR’s own field Harbor HR already has a field of its own with this key. When Harbor HR takes the update, it becomes this field and keeps its value: Sundays 02:00–04:00 Central (vendor-managed) Starts empty on the other 6',
    );
    const changed = page.querySelectorAll('app-change-table')[2]!;
    expect(words(changed.querySelectorAll('tbody tr')[0])).toBe(
      'Δ Changed Servers LIST Environments · core field Columns Host name, IP addresses, role, environment, URL, notes Host name , DNS aliases , IP addresses , role , environment , URL , notes New column starts empty Each server gets an empty DNS aliases cell. Nothing moves.',
    );
    expect(words(changed.querySelector('.diff'))).toBe('DNS aliases');
    expect(words(changed.querySelectorAll('tbody tr')[1]!.querySelector('.chg__meta'))).toBe('TXT Vendor · key escalationNotes stays');
    expect([...page.querySelectorAll('.pubwhat > div')].map((d) => words(d))).toEqual([
      'New systems “New system” offers version 4 of Vended System from the moment you publish.',
      'The 7 existing systems Stay on their version. Each shows Review template update , and moves when its editor accepts. There’s no bulk upgrade.',
      'The draft Becomes version 4 and closes. Publishing goes in the audit log, under your name.',
    ]);
    expect(words(page.querySelector('.savebar'))).toBe('v 4 Checked against the current version when you press Publish, in case someone else published first. Back to the draft Publish version 4');
  });

  it('publishes the next version, then opens the template on its records', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    TestBed.tick();
    const request = http.expectOne({ method: 'POST', url: `${url}/publish` });
    expect(request.request.body).toEqual({ concurrencyStamp: 'stamp-1' });
    request.flush({});
    await settle(fixture);

    expect(navigate).toHaveBeenCalledWith(['/admin/templates', id], { queryParams: { view: 'records' } });
    expect(TestBed.inject(Handover).take(id, 'published')).toEqual({ from: 3, to: 4 });
  });

  it('says someone else published meanwhile, shows what they changed, and brings it into the draft', async () => {
    const { fixture, page } = await render(reviewOf({ newer: SAMS_V4 }));

    expect(words(page.querySelector('#conflict-n'))).toBe(
      '3 4 Not published Sam Whitaker published version 4 at 14:20, after you started this draft Your draft started from version 3, so publishing it as it is would undo what Sam changed. Bring Sam’s changes into your draft, check the review again, and publish it as version 5. Bring version 4 into my draft See what Sam changed',
    );
    expect(tables(page)[0]).toBe('What Sam’s version 4 changed 2 Published today at 14:20');
    expect(words(page.querySelector('app-change-table tbody tr'))).toBe(
      'Δ Changed License count NUM License and contract Help None Named users. Count shared kiosk accounts once. Both kept You changed its range and Sam its help text. Your draft takes Sam’s help text and keeps your range.',
    );
    expect(words(page.querySelector('.savebar__status'))).toBe('v 4 Not published Bring version 4 into the draft first.');

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    await settle(fixture);
    http.expectNone(`${url}/publish`);

    page.querySelector<HTMLButtonElement>('#conflict-n .btn--primary')!.click();
    TestBed.tick();
    const bring = http.expectOne({ method: 'POST', url: `${url}/bring-in` });
    expect(bring.request.body).toEqual({ concurrencyStamp: 'stamp-1', version: 4 });
    bring.flush({});
    await new Promise((resolve) => setTimeout(resolve, 0));
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(reviewOf({ fromVersion: 4, toVersion: 5, base: SAMS_V4.definition, concurrencyStamp: 'stamp-2', template: registerItem({ currentVersion: 4 }) }));
    await settle(fixture);

    expect(page.querySelector('#conflict-n')).toBeNull();
    expect(words(page.querySelector('#rebased-n'))).toBe(
      'Your draft now includes Sam’s version 4 Where you both changed the same thing, yours stays. Below is what your draft changes compared with version 4. It publishes as version 5.',
    );
    expect(show).toHaveBeenCalledWith('Version 4 brought into your draft. It publishes as version 5.');
    expect(words(page.querySelector('#pub-go'))).toBe('Publish version 5');
  });

  it('says nothing was published when someone else published while the review was open', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    TestBed.tick();
    http.expectOne({ method: 'POST', url: `${url}/publish` }).flush({ title: 'Sam Whitaker published version 4 since this draft was started.', currentVersion: 4 }, { status: 409, statusText: 'Conflict' });
    await new Promise((resolve) => setTimeout(resolve, 0));
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(reviewOf({ newer: SAMS_V4 }));
    await settle(fixture);

    expect(words(page.querySelector('#conflict-n p'))).toContain('Nothing was published, and your draft is kept as it was.');
  });

  it('reads the draft again when someone saved it after the review was opened', async () => {
    const { fixture, page } = await render();

    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    TestBed.tick();
    http.expectOne({ method: 'POST', url: `${url}/publish` }).flush({ title: 'Someone else saved this draft.', currentConcurrencyStamp: 'stamp-2' }, { status: 409, statusText: 'Conflict' });
    await new Promise((resolve) => setTimeout(resolve, 0));
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush(reviewOf({ concurrencyStamp: 'stamp-2' }));
    await settle(fixture);

    expect(words(page.querySelector('#stale-n h2'))).toBe('The draft changed after you opened this review');
  });

  it('holds publishing back while the draft has problems', async () => {
    const { fixture, page } = await render(reviewOf({ problems: [{ path: 'fields[5].label', message: 'Enter a label.' }] }));

    expect(words(page.querySelector('#problems-n'))).toBe('1 To fix 1 problem to fix before you can publish Enter a label. Back to the draft');
    expect(words(page.querySelector('.savebar__status'))).toBe('v 4 Not published Fix the draft’s problems first.');
    page.querySelector<HTMLButtonElement>('#pub-go')!.click();
    await settle(fixture);
    http.expectNone(`${url}/publish`);
  });

  it('reviews a new template’s first version', async () => {
    const draft = { sections: REVIEW_BASE.sections, fields: REVIEW_DRAFT.fields.filter((f) => f.key === 'vendorName' || f.key === 'longDescription') };
    const { page } = await render(reviewOf({ fromVersion: 0, toVersion: 1, base: null, draft, fields: [], template: registerItem({ name: 'Cloud Service', currentVersion: 0, publishedAt: null, publishedBy: null, records: [], draft: { baseVersion: 0, createdAt: NOW.toISOString(), createdBy: 'Marcus Lee', updatedAt: NOW.toISOString(), updatedBy: 'Marcus Lee' } }) }));

    expect(words(page.querySelector('.plate__strip'))).toBe('VITALS · Template change notice Cloud Service · draft by Marcus Lee, started today');
    expect(words(page.querySelector('.plate__desc'))).toBe('Version 1 of Cloud Service, a new template. Publishing makes it one people can choose for new systems; until then, nobody can.');
    expect(page.querySelector('.lossless')).toBeNull();
    expect(tables(page)).toEqual(['Fields in version 1 2']);
    expect(words(page.querySelectorAll('.pubwhat > div')[1])).toBe('Existing systems None yet.');
  });

  it('says when there is no draft to publish', async () => {
    const fixture = TestBed.createComponent(PublishPage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    http.expectOne({ method: 'GET', url: `${url}/review` }).flush({ title: 'This template has no draft.' }, { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    expect(words(fixture.nativeElement.querySelector('h1'))).toBe('There’s no draft to publish');
    expect(fixture.nativeElement.querySelector('.regmsg .btn')!.getAttribute('href')).toBe(`/admin/templates/${id}`);
  });
});
