import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse, TemplateRegister } from '../../api/types';
import { AuthService } from '../../auth/auth.service';
import { CLOCK } from '../../shared/dates';
import { SEEDED_TEMPLATES } from '../../shared/template-codes';
import { ToastService } from '../../shared/toast.service';
import { supportDialogs, words } from '../../testing';
import { MARCUS, NOW } from '../testing';
import { TemplatesPage } from './templates-page';
import { REGISTER, registerItem, templateRecord, templateRecords } from './testing';

describe('TemplatesPage', () => {
  const user = signal<MeResponse | null>(MARCUS);
  const show = vi.fn();
  let http: HttpTestingController;

  beforeEach(() => {
    supportDialogs();
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => NOW },
        { provide: AuthService, useValue: { user } },
        { provide: ToastService, useValue: { show } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function settle(fixture: { whenStable(): Promise<unknown> }): Promise<void> {
    await tick();
    await fixture.whenStable();
  }

  /** Lets the page react, while a request is still waiting for its answer. */
  async function tick(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 0));
    TestBed.tick();
  }

  async function render(register: TemplateRegister = REGISTER) {
    const fixture = TestBed.createComponent(TemplatesPage);
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/templates/register' && r.params.get('includeArchived') === 'true').flush(register);
    await settle(fixture);
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  const rows = (page: HTMLElement) => [...page.querySelectorAll('tbody tr')].map((row) => words(row));

  it('lists the templates, systems first, with their versions, drafts and records by version', async () => {
    const { page } = await render();

    expect(words(page.querySelector('.reg__strip'))).toContain('7 active · 1 archived');
    expect(words(page.querySelector('.reg__status p'))).toBe('7 templates · 2 with a draft open');
    expect(rows(page)).toEqual([
      'Systems 3 · Each one appears in the Systems list',
      'DBS Database server Database server A database server or cluster that other systems share. v 1 Published May 20, 2026 by you v1 1 All on the current version Archive…',
      'DEV Developed System Developed System A system the county builds and runs. v 2 Published Mar 3, 2026 by you v2 4 All 4 on the current version Archive…',
      'VND Vended System Vended System A system a vendor builds and supports: vendor, contract and license details. v 3 v 4 Published Jun 12, 2026 by Sam Whitaker Draft By you , saved today at 14:30 v3 5 v2 2 2 on an older version Archive…',
      'Components 4 · Each one is part of a system',
      'DB Database Database One database on a database server. v 1 Published May 20, 2026 by you v1 3 All 3 on the current version Archive…',
      'INT Integration Integration A connection to another product. v 1 Published Jan 14, 2025, when VITALS was installed v1 2 All 2 on the current version Archive…',
      'IFC Interface Interface A feed or file transfer between two systems. v 1 v 2 Published Jan 14, 2025, when VITALS was installed Draft By Sam Whitaker , saved Sep 30 v1 3 All 3 on the current version Archive…',
      'JOB Scheduled Job Scheduled Job A job that runs on a schedule. v 1 Published Jan 14, 2025, when VITALS was installed v1 2 All 2 on the current version Archive…',
    ]);
    const vended = page.querySelectorAll('tbody tr')[3]!;
    expect(vended.querySelector('.rev')!.getAttribute('aria-label')).toBe('Version 3, with a draft of version 4');
    expect([...vended.querySelectorAll('.vtag')].map((tag) => [tag.getAttribute('aria-label'), tag.classList.contains('vtag--old'), tag.getAttribute('href')])).toEqual([
      ['5 systems on version 3', false, `/admin/templates/${SEEDED_TEMPLATES.vendedSystem}?view=records`],
      ['2 systems on version 2, an older version', true, `/admin/templates/${SEEDED_TEMPLATES.vendedSystem}?view=records`],
    ]);
    expect(vended.querySelector('.t-act button')!.getAttribute('aria-label')).toBe('Archive Vended System…');
  });

  it('shows archived templates behind the switch, hatched, with Restore', async () => {
    const { fixture, page } = await render();
    const toggle = page.querySelector<HTMLButtonElement>('.switch')!;
    expect(words(toggle)).toBe('Show archived (1)');

    toggle.click();
    await settle(fixture);

    expect(toggle.getAttribute('aria-checked')).toBe('true');
    expect(words(page.querySelector('.reg__status p'))).toBe('7 templates · 2 with a draft open · 1 archived shown');
    const appliance = [...page.querySelectorAll('tbody tr')].find((row) => row.textContent?.includes('Network Appliance'))!;
    expect(appliance.querySelector('.spine')!.classList.contains('hatch')).toBe(true);
    expect(words(appliance.querySelector('.archtag'))).toBe('Archived Apr 2, 2026 by Sam Whitaker');
    expect(words(appliance.querySelector('.t-act'))).toBe('Restore…');
  });

  it('says a new template isn’t offered until version 1 is published, and links to its draft', async () => {
    const created = registerItem({ id: 't-cloud', name: 'Cloud Service', description: null, currentVersion: 0, publishedAt: null, publishedBy: null, records: [], draft: { baseVersion: 0, createdAt: NOW.toISOString(), createdBy: 'Marcus Lee', updatedAt: NOW.toISOString(), updatedBy: 'Marcus Lee' } });
    const { page } = await render({ active: 1, archived: 0, items: [created] });
    const row = page.querySelectorAll('tbody tr')[1]!;

    expect(words(row)).toBe('CLO Cloud Service Cloud Service No description yet – v 1 Not published yet Draft By you , saved today at 14:32 Not offered yet. Publish version 1 first.');
    expect(row.querySelector('.spine')!.classList.contains('spine--new')).toBe(true);
    expect(row.querySelector('.t-act button')).toBeNull();
    expect(row.querySelector('.rrow__name a')!.getAttribute('href')).toBe('/admin/templates/t-cloud');
  });

  it('creates a new template as a draft and opens it', async () => {
    const { fixture, page } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.querySelector<HTMLButtonElement>('.page-head .btn--primary')!.click();
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;
    expect(words(dialog.querySelector('app-template-starts'))).toBe('It starts with 4 sections · 5 fields 01 Overview Long description Core 02 Environments Servers Core 03 Support contacts Support contacts Core 04 Certificates and secrets Certificates, Secrets Yours to change');

    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    await settle(fixture);
    expect(words(dialog.querySelector('#nt-name-err'))).toBe('Enter a name.');

    const name = dialog.querySelector<HTMLInputElement>('#nt-name')!;
    name.value = 'Cloud Service';
    name.dispatchEvent(new Event('input'));
    dialog.querySelector<HTMLInputElement>('input[value=component]')!.click();
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    const request = http.expectOne('/api/v1/templates/drafts');
    expect(request.request.body).toEqual({ name: 'Cloud Service', appliesTo: 'component' });
    request.flush({ template: registerItem({ id: 't-cloud', name: 'Cloud Service' }), draft: null, baseVersion: 0, base: null, publishedFields: [] });
    await settle(fixture);

    expect(show).toHaveBeenCalledWith('Cloud Service created as a draft. Publish version 1 to offer it.');
    expect(navigate).toHaveBeenCalledWith(['/admin/templates', 't-cloud']);
  });

  it('says when an active template has the name', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('.page-head .btn--primary')!.click();
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;
    const name = dialog.querySelector<HTMLInputElement>('#nt-name')!;
    name.value = 'interface';
    name.dispatchEvent(new Event('input'));

    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http
      .expectOne('/api/v1/templates/drafts')
      .flush({ errors: { name: ['An active template is already called Interface. Choose another name.'] } }, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);

    expect(words(dialog.querySelector('#nt-name-err'))).toBe('An active template is already called Interface. Choose another name.');
    expect(name.getAttribute('aria-invalid')).toBe('true');
    expect(dialog.hasAttribute('open')).toBe(true);
  });

  it('archives a template, listing the records that keep working', async () => {
    const { fixture, page } = await render();
    const integration = [...page.querySelectorAll('tbody tr')].find((row) => row.textContent?.includes('Integration'))!;
    integration.querySelector<HTMLButtonElement>('.t-act button')!.click();
    await tick();
    http.expectOne((r) => r.url === `/api/v1/templates/${SEEDED_TEMPLATES.integration}/records` && r.params.get('pageSize') === '50').flush(
      templateRecords(
        [
          templateRecord({ id: 'c-saml', kind: 'component', name: 'SAML sign-in connector', classCode: null, templateVersion: 1, system: { id: 's-harbor', name: 'Harbor HR', classCode: 'A' } }),
          templateRecord({ id: 'c-dir', kind: 'component', name: 'Directory sync connector', classCode: null, templateVersion: 1, system: { id: 's-key', name: 'Keystone Access', classCode: 'A' } }),
        ],
        { currentVersion: 1 },
      ),
    );
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;

    expect(words(dialog.querySelector('h2'))).toBe('Archive Integration?');
    expect(words(dialog.querySelector('.modal__lede'))).toBe('Integration won’t be offered when someone adds a component. The 2 components made with it keep working, on version 1.');
    expect([...dialog.querySelectorAll('.manifest li')].map((li) => words(li))).toEqual(['INT SAML sign-in connector Part of Harbor HR v1', 'INT Directory sync connector Part of Keystone Access v1']);
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http.expectOne({ method: 'DELETE', url: `/api/v1/templates/${SEEDED_TEMPLATES.integration}` }).flush(registerItem());
    await tick();

    expect(show).toHaveBeenCalledWith('Integration archived. Its 2 components keep working.');
    http.expectOne((r) => r.url === '/api/v1/templates/register').flush(REGISTER);
    await settle(fixture);
    expect(page.querySelector('.switch')!.getAttribute('aria-checked')).toBe('true');
  });

  it('restores an archived template, or says why it can’t', async () => {
    const { fixture, page } = await render();
    page.querySelector<HTMLButtonElement>('.switch')!.click();
    await settle(fixture);
    const appliance = [...page.querySelectorAll('tbody tr')].find((row) => row.textContent?.includes('Network Appliance'))!;
    appliance.querySelector<HTMLButtonElement>('.t-act button')!.click();
    await settle(fixture);
    const dialog = page.querySelector('dialog')!;

    expect(words(dialog.querySelector('.modal__lede'))).toBe('It’s offered again when someone adds a system, as version 1, and it can be edited again.');
    expect(words(dialog.querySelector('.manifest'))).toBe('Archived Apr 2, 2026 by Sam Whitaker No records NET Network Appliance Firewalls, load balancers and switches. Systems');
    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http
      .expectOne({ method: 'POST', url: '/api/v1/templates/t-net/restore' })
      .flush({ title: 'An active template is already called Network Appliance. Rename it first, then restore this one.' }, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
    expect(words(dialog.querySelector('.dlg-err'))).toBe('An active template is already called Network Appliance. Rename it first, then restore this one.');

    dialog.querySelector<HTMLButtonElement>('[type=submit]')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/templates/t-net/restore' }).flush(registerItem());
    await tick();
    expect(show).toHaveBeenCalledWith('Network Appliance restored. It’s offered for new systems again.');
    http.expectOne((r) => r.url === '/api/v1/templates/register').flush(REGISTER);
    await settle(fixture);
  });

  it('says when the register didn’t load', async () => {
    const fixture = TestBed.createComponent(TemplatesPage);
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/templates/register').flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    expect(words(fixture.nativeElement.querySelector('.regmsg'))).toBe('The templates didn’t load The server had a problem (error 500). Try again in a moment. Try again');
  });
});
