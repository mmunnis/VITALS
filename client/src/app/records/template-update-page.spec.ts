import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { RecordResponse, TemplateVersion } from '../api/types';
import { Handover } from '../shared/handover';
import { words } from '../testing';
import { editPageProviders, shownToasts } from './edit/testing';
import { TemplateUpdatePage } from './template-update-page';
import { HARBOR_ID, harbor } from './testing';

function version(n: number, fields: TemplateVersion['fields']): TemplateVersion {
  return { templateId: 't-vended', version: n, createdAt: '2026-10-01T15:00:00Z', createdBy: 'Administrator', sections: [{ key: 'vendor', title: 'Vendor', order: 40 }], fields };
}

const field = (key: string, label: string, extra: Partial<TemplateVersion['fields'][number]> = {}): TemplateVersion['fields'][number] => ({
  key, section: 'vendor', label, type: 'text', settings: null, help: null, required: false, order: 10, pinned: false, ...extra,
});

const v1 = version(1, [field('vendorName', 'Vendor name'), field('contractNumber', 'Contract number')]);
const v2 = version(2, [field('vendorName', 'Vendor', { required: true }), field('vendorStatusPage', 'Vendor status page', { type: 'url' })]);

describe('TemplateUpdatePage', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        ...editPageProviders(),
        provideRouter(
          [
            { path: 'systems/:id/template-update', component: TemplateUpdatePage, data: { kind: 'system' } },
            { path: 'systems/:id', children: [] },
            { path: 'systems/:id/edit', children: [] },
          ],
          withComponentInputBinding(),
        ),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => http.verify());

  async function open(record: RecordResponse = harbor({ templateCurrentVersion: 2, values: { ...harbor().values, contractNumber: 'NW-22-0193' } })): Promise<HTMLElement> {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/template-update`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(record);
    (await vi.waitFor(() => http.expectOne('/api/v1/templates/t-vended/versions/1'))).flush(v1);
    http.expectOne('/api/v1/templates/t-vended/versions/2').flush(v2);
    await harness.fixture.whenStable();
    return harness.routeNativeElement!;
  }

  it('says what the update does to the record, field by field', async () => {
    const page = await open();

    expect(words(page.querySelector('.ecn__title'))).toBe(
      'Harbor HR · Vended System Review template update Version 2 of Vended System changes some fields. Harbor HR is on version 1. This is what moving it to version 2 does to Harbor HR, field by field.',
    );
    expect([...page.querySelectorAll('.ecn__grid .cell')].map((c) => words(c))).toEqual([
      'Fields added 1 Each starts empty',
      'Fields removed 1 1 value moves to this record only',
      'Fields changed 1 No value moves',
      'Harbor HR’s values All kept 1 moves to a field added to this record only',
    ]);
    expect([...page.querySelectorAll('.rsec__title')].map((h) => words(h))).toEqual(['Fields added', 'Fields removed', 'Fields changed']);
    expect(words(page.querySelector('#h-removed')!.closest('section')!.querySelector('tbody'))).toBe(
      '− Removed Contract number TEXT Vendor Moves to this record only Its value stays in Vendor, as a field added to Harbor HR only: NW-22-0193',
    );
    expect(words(page.querySelector('.savebar'))).toBe('Accepting moves only Harbor HR. Other records on Vended System move when their editors accept. Not now Accept update');
  });

  it('accepts the update and opens the record page, telling it what moved', async () => {
    const page = await open();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Accept update')!.click();
    const post = await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/upgrade-template` }));
    expect(post.request.body).toEqual({ concurrencyStamp: 'stamp' });
    post.flush({
      record: harbor({
        templateVersion: 2,
        templateCurrentVersion: 2,
        values: { ...harbor().values, contractNumber: 'NW-22-0193' },
        extraFields: [field('contractNumber', 'Contract number')],
      }),
      errors: {},
    });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalled());

    expect(navigate).toHaveBeenCalledWith(['/systems', HARBOR_ID]);
    expect(TestBed.inject(Handover).take(HARBOR_ID, 'upgraded')).toEqual({
      templateName: 'Vended System',
      from: 1,
      to: 2,
      moved: [{ key: 'contractNumber', where: 'Vendor', label: 'Contract number', value: 'NW-22-0193', why: 'Removed from the template.' }],
      empty: ['Vendor status page'],
      errors: {},
    });
    expect(shownToasts).toHaveBeenCalledWith('Updated Harbor HR to Vended System v2.');
  });

  it('opens the edit page when values break the new rules', async () => {
    const page = await open();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Accept update')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/upgrade-template` }))).flush({
      record: harbor({ templateVersion: 2, templateCurrentVersion: 2 }),
      errors: { 'values.vendorName': ['Must be 10 characters or fewer.'] },
    });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalled());

    expect(navigate.mock.calls[0]![0]).toEqual(['/systems', HARBOR_ID, 'edit']);
    expect(shownToasts).toHaveBeenCalledWith('Updated Harbor HR to Vended System v2. One value needs fixing.');
  });

  it('says when someone else changed the record first, and reads it again', async () => {
    const page = await open();
    [...page.querySelectorAll<HTMLButtonElement>('.savebar button')].find((b) => words(b) === 'Accept update')!.click();
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/records/${HARBOR_ID}/upgrade-template` }))).flush(
      { title: 'Someone else changed this record.', currentConcurrencyStamp: 'stamp-2' },
      { status: 409, statusText: 'Conflict' },
    );
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor({ templateCurrentVersion: 2, concurrencyStamp: 'stamp-2' }));
    await vi.waitFor(() => expect(words(page.querySelector('#tu-failure'))).toBe('Someone else changed Harbor HR since this page opened. The page now shows the update as it is; review it again.'));
  });

  it('says when the record is already on the newest version', async () => {
    void harness.navigateByUrl(`/systems/${HARBOR_ID}/template-update`);
    (await vi.waitFor(() => http.expectOne(`/api/v1/systems/${HARBOR_ID}`))).flush(harbor());
    await harness.fixture.whenStable();

    expect(words(harness.routeNativeElement!.querySelector('h1'))).toBe('Harbor HR is up to date');
  });
});
