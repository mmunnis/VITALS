import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import type { LookupValue, TemplateDefinition } from '../../api/types';
import { LookupsService } from '../../shared/lookups.service';
import { ToastService } from '../../shared/toast.service';
import { words } from '../../testing';
import type { DraftField, PlacedProblem, Settings } from './draft-model';
import { TypeSettings } from './type-settings';
import { field } from './testing';

const LINK_TYPES: LookupValue[] = [
  { code: 'depends-on', label: 'Depends on', sortOrder: 10, isActive: true, reviewCycleDays: null, inverseLabel: 'Required by' },
  { code: 'integrates-with', label: 'Integrates with', sortOrder: 20, isActive: true, reviewCycleDays: null, inverseLabel: 'Integrated with' },
  { code: 'replaced-by', label: 'Replaced by', sortOrder: 30, isActive: true, reviewCycleDays: null, inverseLabel: 'Replaces' },
];

describe('TypeSettings', () => {
  const show = vi.fn();

  beforeEach(() => {
    show.mockClear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: LookupsService, useValue: { values: () => LINK_TYPES } }, { provide: ToastService, useValue: { show } }],
    });
  });

  function draft(type: string, settings: Settings | null, key = 'f'): DraftField {
    return { id: `f:${key}`, key, label: 'Field', type, settings, help: '', required: false, pinned: false };
  }

  async function render(f: DraftField, options: { problems?: PlacedProblem[]; published?: boolean; before?: TemplateDefinition['fields'][number] | null } = {}) {
    const fixture = TestBed.createComponent(TypeSettings);
    fixture.componentRef.setInput('field', f);
    fixture.componentRef.setInput('problems', options.problems ?? []);
    fixture.componentRef.setInput('published', options.published ?? false);
    fixture.componentRef.setInput('before', options.before ?? null);
    const changes: (Settings | null)[] = [];
    fixture.componentInstance.changed.subscribe((s) => {
      changes.push(s);
      fixture.componentRef.setInput('field', { ...fixture.componentInstance.field(), settings: s });
    });
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement, changes };
  }

  async function type(fixture: ComponentFixture<TypeSettings>, selector: string, value: string): Promise<void> {
    const box = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(selector)!;
    box.value = value;
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('sets a text’s longest and its lines', async () => {
    const { fixture, element, changes } = await render(draft('text', { multiline: true }));
    expect(words(element.querySelector('h3'))).toBe('TXT Text settings');

    await type(fixture, '#p-max', '500');
    element.querySelector<HTMLInputElement>('#p-multi')!.click();
    await fixture.whenStable();
    await type(fixture, '#p-max', '');

    expect(changes).toEqual([{ multiline: true, maxLength: 500 }, { maxLength: 500 }, null]);
  });

  it('sets a number’s range, and shows its problem', async () => {
    const { fixture, element, changes } = await render(draft('number', { min: 0 }), { problems: [{ section: null, field: 'f:f', at: 'settings.min', message: 'The minimum must not be greater than the maximum.' }] });

    await type(fixture, '#p-maxn', '50000');
    expect(changes).toEqual([{ min: 0, max: 50000 }]);
    expect(words(element.querySelector('#p-min-err'))).toBe('The minimum must not be greater than the maximum.');
    expect(element.querySelector('#p-min')!.getAttribute('aria-invalid')).toBe('true');
  });

  it('watches a date and names an external reference’s system', async () => {
    const date = await render(draft('date', null));
    date.element.querySelector<HTMLInputElement>('#p-watch')!.click();
    expect(date.changes).toEqual([{ watch: true }]);

    const reference = await render(draft('externalReference', null));
    await type(reference.fixture, '#p-source', 'ServiceNow CI');
    expect(reference.changes).toEqual([{ source: 'ServiceNow CI' }]);
  });

  it('edits a table’s columns: keys from labels, places, removing; a published column keeps its key and type', async () => {
    const before = field('licenseEntitlements', 'License entitlements', { type: 'table', settings: { columns: [{ key: 'module', label: 'Module', type: 'text' }] } });
    const { fixture, element, changes } = await render(draft('table', { columns: [{ key: 'module', label: 'Module', type: 'text' }] }, 'licenseEntitlements'), { published: true, before });

    element.querySelector<HTMLButtonElement>('#p-addcol')!.click();
    await fixture.whenStable();
    await type(fixture, '#p-col-1', 'Seats');
    const kind = element.querySelector<HTMLSelectElement>('#p-colt-1')!;
    kind.value = 'number';
    kind.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    await type(fixture, '#p-col-0', 'Module name');
    element.querySelector<HTMLButtonElement>('[aria-label="Move column 2 earlier"]')!.click();
    await fixture.whenStable();

    expect(changes.at(-1)).toEqual({ columns: [{ key: 'seats', label: 'Seats', type: 'number' }, { key: 'module', label: 'Module name', type: 'text' }] });
    expect([...element.querySelectorAll('.coled__key')].map((k) => words(k))).toEqual(['seats', 'module']);
    expect(element.querySelector<HTMLSelectElement>('#p-colt-0')!.value).toBe('number');
    expect(words(element.querySelector('.fixedtype'))).toBe('Text');
    expect(element.querySelector('[aria-label="Remove column 2"]')).toBeNull();
    element.querySelector<HTMLButtonElement>('[aria-label="Remove column 1"]')!.click();
    await fixture.whenStable();
    expect(changes.at(-1)).toEqual({ columns: [{ key: 'module', label: 'Module name', type: 'text' }] });
    expect(show).toHaveBeenCalledWith('Column Seats removed.');
  });

  it('chooses a list’s item type until it is published, and shows the item’s settings', async () => {
    const fresh = await render(draft('list', null));
    const item = fresh.element.querySelector<HTMLSelectElement>('#p-item')!;
    item.value = 'text';
    item.dispatchEvent(new Event('change'));
    await fresh.fixture.whenStable();
    await type(fresh.fixture, '#p-max', '80');
    expect(fresh.changes).toEqual([{ itemType: 'text' }, { itemType: 'text', itemSettings: { maxLength: 80 } }]);

    const contacts = await render(draft('list', { itemType: 'contact' }), { published: true });
    expect(contacts.element.querySelector('#p-item')).toBeNull();
    expect(words(contacts.element.querySelector('.fixed'))).toBe('CON Contact Fixed');
    expect(words([...contacts.element.querySelectorAll('.help')].at(-1))).toBe(
      'Each item is a contact: a person or team with role, phone, email, directory link and whether they are internal. Contact has no settings of its own.',
    );
  });

  it('chooses which parts of a server a list of servers shows, and how the table reads', async () => {
    const before = field('environments', 'Servers', { section: 'environments', type: 'list', settings: { itemType: 'server' } });
    const { fixture, element, changes } = await render(draft('list', { itemType: 'server' }, 'environments'), { published: true, before });

    expect(words(element.querySelector('.colpv'))).toBe('Host name IP addresses Role Environment URL Notes');
    element.querySelector<HTMLInputElement>('#p-sc-aliases')!.click();
    await fixture.whenStable();
    expect(changes.at(-1)).toEqual({ itemType: 'server', itemSettings: { columns: ['host', 'ips', 'role', 'environment', 'url', 'notes', 'aliases'] } });
    for (let i = 0; i < 5; i++) {
      element.querySelector<HTMLButtonElement>('[aria-label="Move DNS aliases earlier"]')!.click();
      await fixture.whenStable();
    }

    expect(changes.at(-1)).toEqual({ itemType: 'server', itemSettings: { columns: ['host', 'aliases', 'ips', 'role', 'environment', 'url', 'notes'] } });
    expect(element.querySelector<HTMLButtonElement>('[aria-label="Move DNS aliases earlier"]')!.disabled).toBe(true);
    expect(element.querySelector('.colpv .is-new')!.textContent).toBe('DNS aliases');
    expect(element.querySelector<HTMLInputElement>('#p-sc-host')!.disabled).toBe(true);
  });

  it('allows some link types, every one when the setting is left out', async () => {
    const { fixture, element, changes } = await render(draft('recordLink', null));
    expect([...element.querySelectorAll('.ltype')].map((l) => words(l))).toEqual([
      'Depends on The other record shows “Required by”.',
      'Integrates with The other record shows “Integrated with”.',
      'Replaced by The other record shows “Replaces”.',
    ]);
    expect([...element.querySelectorAll<HTMLInputElement>('.ltype input')].every((i) => i.checked)).toBe(true);

    element.querySelector<HTMLInputElement>('#p-lt-2')!.click();
    await fixture.whenStable();

    expect(changes).toEqual([{ linkTypes: ['depends-on', 'integrates-with'] }]);
    expect(words(element.querySelector('.help'))).toContain('a link type added there isn’t allowed here until you tick it.');
  });

  it('says when a type has no settings of its own', async () => {
    const { element } = await render(draft('richText', null));

    expect(words(element)).toBe('RTF Rich text settings Rich text has no settings of its own: formatted notes and procedures with headings, lists, links, code and tables.');
  });
});
