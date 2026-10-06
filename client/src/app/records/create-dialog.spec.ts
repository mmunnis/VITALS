import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import type { RecordResponse, TemplateDetails, TemplateSummary } from '../api/types';
import { Handover } from '../shared/handover';
import { LookupsService } from '../shared/lookups.service';
import { TemplatesService } from '../shared/templates.service';
import { ToastService } from '../shared/toast.service';
import { supportDialogs, words } from '../testing';
import { LOOKUPS } from './edit/testing';
import { CreateDialog } from './create-dialog';
import { FEED_ID, HARBOR_ID, feed, harbor } from './testing';
import { suggestedType, templateCards } from './template-cards';

const VENDED = '5eed0000-0000-7000-8000-000000000001';
const DEVELOPED = '5eed0000-0000-7000-8000-000000000002';
const INTERFACE = '5eed0000-0000-7000-8000-000000000003';

function details(id: string, name: string, sections: [string, string][], fields: [string, string, string][], appliesTo: 'system' | 'component' = 'system'): TemplateDetails {
  return {
    id, name, appliesTo, description: `${name}, described.`, currentVersion: 1, isArchived: false, updatedAt: '2026-10-01T00:00:00Z', updatedBy: 'System',
    sections: sections.map(([key, title], i) => ({ key, title, order: 40 + i * 10 })),
    fields: fields.map(([key, section, label], i) => ({ key, section, label, type: 'text', settings: null, help: null, required: false, order: 10 + i, pinned: false })),
  };
}

const vended = details(VENDED, 'Vended System', [['vendor', 'Vendor'], ['license', 'License and contract'], ['certificatesAndSecrets', 'Certificates and secrets']], [['vendorName', 'vendor', 'Vendor name']]);
const developed = details(DEVELOPED, 'Developed System', [['development', 'Development'], ['certificatesAndSecrets', 'Certificates and secrets']], [
  ['repositories', 'development', 'Repositories'],
  ['buildAndDeploy', 'development', 'Build and deploy'],
]);
const iface = details(INTERFACE, 'Interface', [['interface', 'Interface']], [['direction', 'interface', 'Direction']], 'component');

const summary = (t: TemplateDetails): TemplateSummary => ({ id: t.id, name: t.name, appliesTo: t.appliesTo, description: t.description, currentVersion: 1, isArchived: false, updatedAt: t.updatedAt, updatedBy: 'System' });

describe('template cards', () => {
  it('say what each template adds that the others don’t, and what is in a single section', () => {
    expect(templateCards([vended, developed])).toEqual([
      { id: VENDED, name: 'Vended System', version: 1, description: 'Vended System, described.', code: 'VND', adds: ['Vendor', 'License and contract'], fields: null },
      { id: DEVELOPED, name: 'Developed System', version: 1, description: 'Developed System, described.', code: 'DEV', adds: ['Development'], fields: 'repositories, build and deploy' },
    ]);
    expect(templateCards([{ ...vended, id: 'x-1', name: 'Hosted Service' }])[0]!.code).toBe('HOS');
  });

  it('suggest the system type a template is named for', () => {
    expect(suggestedType('Vended System', LOOKUPS['SystemType']!)).toBe('Vended');
    expect(suggestedType('Hosted Service', LOOKUPS['SystemType']!)).toBeNull();
  });

  it('suggest Infrastructure for the seeded Database server template', () => {
    const types = [...LOOKUPS['SystemType']!, { code: 'Infrastructure', label: 'Infrastructure', sortOrder: 30, isActive: true, reviewCycleDays: null, inverseLabel: null }];

    expect(suggestedType('Database server', types, '5eed0000-0000-7000-8000-000000000006')).toBe('Infrastructure');
    expect(suggestedType('Database server', LOOKUPS['SystemType']!, '5eed0000-0000-7000-8000-000000000006')).toBeNull();
  });
});

@Component({
  selector: 'app-host',
  imports: [CreateDialog],
  template: `<app-create-dialog [kind]="kind()" [system]="system()" [parentId]="parentId()" />`,
})
class Host {
  readonly kind = signal<'system' | 'component'>('system');
  readonly system = signal<RecordResponse | null>(null);
  readonly parentId = signal<string | null>(null);
  readonly dialog = viewChild.required(CreateDialog);
}

describe('CreateDialog', () => {
  let http: HttpTestingController;
  const show = vi.fn();

  beforeEach(() => {
    supportDialogs();
    show.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ToastService, useValue: { show } },
        { provide: LookupsService, useValue: { values: (category: string) => LOOKUPS[category] ?? [] } },
        { provide: TemplatesService, useValue: { load: async () => [vended, developed, iface].map(summary), find: (id: string) => (id === 't-interface' ? { name: 'Interface' } : undefined) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(kind: 'system' | 'component', system: RecordResponse | null = null, parentId: string | null = null) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.kind.set(kind);
    fixture.componentInstance.system.set(system);
    fixture.componentInstance.parentId.set(parentId);
    await fixture.whenStable();
    fixture.componentInstance.dialog().open();
    const templates = kind === 'system' ? [vended, developed] : [iface];
    for (const template of templates) {
      (await vi.waitFor(() => http.expectOne(`/api/v1/templates/${template.id}`))).flush(template);
    }

    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function click(element: HTMLElement, name: string): void {
    [...element.querySelectorAll<HTMLButtonElement>('button')].find((b) => words(b) === name)!.click();
  }

  it('asks for a system’s template, name, type and class', async () => {
    const { element } = await open('system');

    expect(words(element.querySelector('h2'))).toBe('New system');
    expect([...element.querySelectorAll('.tplcard')].map((card) => words(card))).toEqual([
      'VND Vended System v1 , version 1 Vended System, described. Adds Vendor License and contract',
      'DEV Developed System v1 , version 1 Developed System, described. Adds Development · repositories, build and deploy',
    ]);
    expect([...element.querySelectorAll('.radios label')].map((l) => words(l))).toEqual(['Vended', 'Developed']);
    expect([...element.querySelectorAll('.classpick input')].map((i) => i.getAttribute('aria-label'))).toEqual([
      'Class A, reviewed every 90 days', 'Class B, reviewed every 180 days', 'Class C, reviewed every 365 days', 'Class D, reviewed every 365 days',
    ]);
    await vi.waitFor(() => expect(document.activeElement).toBe(element.querySelector('.tplcard input')));
  });

  it('says what is missing, and creates nothing', async () => {
    const { fixture, element } = await open('system');
    click(element, 'Create system');
    await fixture.whenStable();

    expect([...element.querySelectorAll('.ferror')].map((p) => words(p))).toEqual(['Choose a template.', 'Enter a name.', 'Choose a type.', 'Choose a class.']);
    expect(document.activeElement).toBe(element.querySelector('.tplcard input'));
  });

  it('creates the system and opens its edit page, saying it is new', async () => {
    const { fixture, element } = await open('system');
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'Beacon Evidence';
    name.dispatchEvent(new Event('input'));
    element.querySelector<HTMLInputElement>('.classpick input')!.click();
    await fixture.whenStable();
    expect(element.querySelector<HTMLInputElement>('.radios input')!.checked).toBe(true);

    click(element, 'Create system');
    const post = await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/v1/systems' }));
    expect(post.request.body).toEqual({ templateId: VENDED, name: 'Beacon Evidence', typeCode: 'Vended', classCode: 'A' });
    post.flush(harbor({ id: 'new-1', name: 'Beacon Evidence' }), { status: 201, statusText: 'Created' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/systems', 'new-1', 'edit']));
    expect(TestBed.inject(Handover).take('new-1', 'created')).toBe(true);

    expect(show).toHaveBeenCalledWith('Created Beacon Evidence.');
    expect(element.querySelector('dialog')!.hasAttribute('open')).toBe(false);
  });

  it('says when the name is taken, and links to the system that has it', async () => {
    const { fixture, element } = await open('system');
    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'harbor hr';
    name.dispatchEvent(new Event('input'));
    element.querySelector<HTMLInputElement>('.classpick input')!.click();
    click(element, 'Create system');
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/v1/systems' }))).flush(
      { title: 'A system named Harbor HR already exists.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    (await vi.waitFor(() => http.expectOne((r) => r.url === '/api/v1/systems' && r.params.get('q') === 'harbor hr'))).flush({
      items: [{ id: HARBOR_ID, name: 'Harbor HR' }],
      total: 1,
      page: 1,
      pageSize: 25,
    });
    await vi.waitFor(() => expect(element.querySelector('.ferror__fix')).not.toBeNull());
    await fixture.whenStable();

    expect(words(element.querySelector('#cr-name-err'))).toBe('A system named Harbor HR already exists. Use a different name, or open Harbor HR to edit it.');
    expect(element.querySelector('.ferror__fix a')!.getAttribute('href')).toBe(`/systems/${HARBOR_ID}`);
    expect(name.getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(name);
  });

  it('says why a component wasn’t added when it isn’t about the name or template', async () => {
    const { fixture, element } = await open('component', harbor(), FEED_ID);
    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'Benefits carrier feed';
    name.dispatchEvent(new Event('input'));
    click(element, 'Create component');
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/systems/${HARBOR_ID}/components` }))).flush(
      { title: 'One or more validation errors occurred.', status: 400, errors: { 'placement.parentComponentId': ['Components nest at most two levels deep.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await vi.waitFor(() => expect(element.querySelector('.dlg-err')).not.toBeNull());
    expect(words(element.querySelector('.dlg-err'))).toBe('Components nest at most two levels deep.');

    click(element, 'Create component');
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/systems/${HARBOR_ID}/components` }))).flush(
      { title: 'This system is archived. Restore it before adding components.', status: 409 },
      { status: 409, statusText: 'Conflict' },
    );
    await vi.waitFor(() => expect(words(element.querySelector('.dlg-err'))).toBe('This system is archived. Restore it before adding components.'));
    await fixture.whenStable();
    expect(name.getAttribute('aria-invalid')).toBeNull();
  });

  it('adds a component where it was asked from, last among its siblings', async () => {
    const system = harbor();
    const { fixture, element } = await open('component', system, FEED_ID);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    expect(words(element.querySelector('#cr-lede'))).toBe(
      'A part of Harbor HR with a record of its own, such as a feed, a connection or a job. It takes Harbor HR’s class (A). Everything else goes on the next page.',
    );
    expect([...element.querySelectorAll('.tree__opt')].map((o) => words(o))).toEqual(['A Directly under Harbor HR System', 'Under Payroll export feed Interface']);
    expect(element.querySelectorAll<HTMLInputElement>('.tree__opt input')[1]!.checked).toBe(true);

    element.querySelector<HTMLInputElement>('.tplcard input')!.click();
    const name = element.querySelector<HTMLInputElement>('#cr-name')!;
    name.value = 'Benefits carrier feed';
    name.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    click(element, 'Create component');
    const post = await vi.waitFor(() => http.expectOne({ method: 'POST', url: `/api/v1/systems/${HARBOR_ID}/components` }));
    expect(post.request.body).toEqual({ templateId: INTERFACE, name: 'Benefits carrier feed', placement: { parentComponentId: FEED_ID, sortOrder: 0 } });
    post.flush(feed({ id: 'c-new', name: 'Benefits carrier feed' }), { status: 201, statusText: 'Created' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/components', 'c-new', 'edit']));
    expect(TestBed.inject(Handover).take('c-new', 'created')).toBe(true);
  });
});
