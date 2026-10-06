import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { form } from '@angular/forms/signals';
import { FIELD_TYPES } from '../../fields/field-types';
import { feed, field, harbor, section } from '../testing';
import { type RecordDraft, aliasList, changesOf, editSections, recordDraft, updateRequest } from './edit-model';
import { describePath, nodeAt, parsePath, placeErrors, standing } from './error-paths';

/** Harbor HR with its own Operations section, as the API sends it (layout and extra definitions agree). */
function harborHr() {
  return harbor({
    extraSections: [{ key: 'operations', title: 'Operations', order: 90 }],
    extraFields: [{ key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
  });
}

describe('the edit page’s model', () => {
  it('makes a draft of every field of the layout, empty ones included', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);

    expect(draft).toMatchObject({ name: 'Harbor HR', aliases: 'HRIS, Harbor', typeCode: 'Vended', classCode: 'A', ownerName: 'Dana Whitfield' });
    expect(draft.values['renewalDate']).toBe('');
    expect(draft.values['licenseCount']).toBeNull();
    expect(draft.values['environments']).toEqual([
      expect.objectContaining({ id: 's1', ips: '10.20.4.11', notes: '' }),
      expect.objectContaining({ id: 's2', ips: '10.30.4.11' }),
    ]);
    expect(draft.values['maintenanceWindow']).toBe('Sundays 02:00–04:00 Central');
  });

  it('reads aliases typed with commas', () => {
    expect(aliasList(' HRIS, ,Harbor ,the HR system,')).toEqual(['HRIS', 'Harbor', 'the HR system']);
  });

  it('lays out the template’s sections and the record’s own, pinned fields included, with servers and contacts alone', () => {
    const sections = editSections(harborHr(), recordDraft(harborHr(), FIELD_TYPES), FIELD_TYPES);

    expect(sections.map((s) => s.title)).toEqual(['Overview', 'Environments', 'Support contacts', 'Vendor', 'License and contract', 'Certificates and secrets', 'Operations']);
    expect(sections[0]!.items.map((i) => [i.field.key, i.layout])).toEqual([
      ['serviceNowCi', 'inline'],
      ['longDescription', 'wide'],
    ]);
    expect(sections[1]!.items[0]!.field.alone).toBe(true);
    expect(sections[5]!.items.map((i) => i.field.alone)).toEqual([false, false]);
    expect(sections[6]).toMatchObject({ local: true, items: [expect.objectContaining({ local: true })] });
  });

  it('shows fields and sections added on the page, and drops a record-only field removed there', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);
    draft.extraSections = [...draft.extraSections, { key: 'disasterRecovery', title: 'Disaster recovery', order: 95 }];
    draft.extraFields = [{ key: 'rto', section: 'disasterRecovery', label: 'Recovery time', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }];
    const sections = editSections(harborHr(), draft, FIELD_TYPES);

    expect(sections.map((s) => s.title).slice(-1)).toEqual(['Disaster recovery']);
    expect(sections.some((s) => s.title === 'Operations')).toBe(false);
    expect(sections.at(-1)!.items[0]!.field).toMatchObject({ key: 'rto', source: 'record' });
  });

  it('lists what changed: columns, values that send something different, and typed secret values', () => {
    const before = recordDraft(harborHr(), FIELD_TYPES);
    const after: RecordDraft = structuredClone(before);
    after.aliases = 'HRIS,Harbor';
    after.ownerEmail = 'dana@riverton.example';
    after.values['contractNumber'] = '';
    after.values['vendorName'] = 'Northwind';
    (after.values['environments'] as { ips: string }[])[0]!.ips = '10.20.4.31';
    const sections = editSections(harborHr(), after, FIELD_TYPES);

    expect(changesOf(before, after, sections, [{ fieldKey: 'secrets', valueId: 'a2', name: 'Northwind API client secret' }])).toEqual([
      { key: 'column-ownerName', section: 'Identity', label: 'Owner' },
      { key: 'environments', section: 'Environments', label: 'Servers' },
      { key: 'vendorName', section: 'Vendor', label: 'Vendor name' },
      { key: 'secret:secrets/a2', section: 'Certificates and secrets', label: 'Value of Northwind API client secret' },
    ]);
  });

  it('sends every member, every field’s value cleaned, and no class for a component', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);
    draft.shortDescription = '  ';
    draft.values['vendorName'] = 'Northwind';
    const request = updateRequest('system', harborHr(), draft, FIELD_TYPES);

    expect(request).toMatchObject({ name: 'Harbor HR', shortDescription: null, aliases: ['HRIS', 'Harbor'], typeCode: 'Vended', classCode: 'A', concurrencyStamp: 'stamp' });
    expect(request.extraFields.map((f) => f.key)).toEqual(['maintenanceWindow']);
    expect(request.values).toMatchObject({ vendorName: 'Northwind', contractNumber: null, renewalDate: null, licenseCount: null, secrets: null });
    expect((request.values['environments'] as unknown[])[0]).toEqual({ id: 's1', host: 'hrapp-p01.corp.riverton.example', ips: '10.20.4.11', role: 'App', environment: 'Production', url: 'https://harbor.riverton.example' });
    expect(Object.keys(request.values)).toHaveLength(11);

    const component = updateRequest('component', feed(), recordDraft(feed(), FIELD_TYPES), FIELD_TYPES);
    expect('classCode' in component).toBe(false);
    expect((component.values['secrets'] as object[])[0]).not.toHaveProperty('hasStoredValue');
  });

  it('sends a value of a type it doesn’t know exactly as stored', () => {
    const odd = harbor({ layout: [section('x', 'X', [field('beam', 'x', 'Beam', 'hologram')])], values: { beam: { power: 3, label: '' } } });
    expect(updateRequest('system', odd, recordDraft(odd, FIELD_TYPES), FIELD_TYPES).values).toEqual({ beam: { power: 3, label: '' } });
  });
});

describe('the API’s error paths', () => {
  it('reads properties, ids and indexes', () => {
    expect(parsePath('values.environments[0199b1a0-0000-7000-8000-0000000000aa].ips[1]')).toEqual([
      { prop: 'values' },
      { prop: 'environments' },
      { id: '0199b1a0-0000-7000-8000-0000000000aa' },
      { prop: 'ips' },
      { index: 1 },
    ]);
    expect(parsePath('name')).toEqual([{ prop: 'name' }]);
  });

  it('places each message on its input, or the nearest one the page has', () => {
    const model = signal(recordDraft(harborHr(), FIELD_TYPES));
    const tree = TestBed.runInInjectionContext(() => form(model));
    const values = tree.values as unknown as Record<string, Record<number, Record<string, unknown>>>;

    expect(nodeAt(tree, 'values.environments[S2].host')).toBe(values['environments']![1]!['host']);
    expect(nodeAt(tree, 'values.environments[s1].ips[1]')).toBe(values['environments']![0]!['ips']);
    expect(nodeAt(tree, 'aliases[3]')).toBe(tree.aliases);
    expect(nodeAt(tree, 'values.gone.part')).toBe(tree.values);
    expect(nodeAt(tree, 'document')).toBe(tree);

    const placed = placeErrors(tree, { 'values.vendorName': ['Too long.', 'Odd.'], name: ['Enter a name.'] });
    expect(standing(tree, placed).map((e) => [e.path, e.message])).toEqual([
      ['values.vendorName', 'Too long.'],
      ['values.vendorName', 'Odd.'],
      ['name', 'Enter a name.'],
    ]);
    expect(standing(tree, placed)[2]!.fieldTree).toBe(tree.name);

    // A problem stands until its value changes.
    tree.name().value.set('Harbor HR Cloud');
    expect(standing(tree, placed).map((e) => e.path)).toEqual(['values.vendorName', 'values.vendorName']);
  });

  it('keeps a problem on its row when rows move, and drops it when the row goes', () => {
    const model = signal(recordDraft(harborHr(), FIELD_TYPES));
    const tree = TestBed.runInInjectionContext(() => form(model));
    const values = tree.values as unknown as Record<string, Record<number, Record<string, unknown>>>;
    const placed = placeErrors(tree, { 'values.environments[s2].host': ['harbor_x is not a valid host name.'] });

    const environments = () => model().values['environments'] as unknown[];
    model.update((draft) => ({ ...draft, values: { ...draft.values, environments: [...environments()].reverse() } }));
    expect(standing(tree, placed).map((e) => e.fieldTree)).toEqual([values['environments']![0]!['host']]);

    model.update((draft) => ({ ...draft, values: { ...draft.values, environments: environments().slice(1) } }));
    expect(standing(tree, placed)).toEqual([]);
  });

  it('counts a plain list’s items as the API does, without the blank ones', () => {
    const record = harbor({ layout: [section('net', 'Network', [field('dns', 'net', 'DNS servers', 'list', { settings: { itemType: 'ipAddress' } })])], values: { dns: ['10.0.0.1', 'bad'] } });
    const model = signal(recordDraft(record, FIELD_TYPES));
    const tree = TestBed.runInInjectionContext(() => form(model));
    model.update((draft) => ({ ...draft, values: { dns: ['10.0.0.1', '', 'bad'] } }));

    const placed = placeErrors(tree, { 'values.dns[1]': ['bad is not a valid IP address.'] });
    const dns = tree.values as unknown as Record<string, Record<number, unknown>>;
    expect(standing(tree, placed).map((e) => [e.path, e.fieldTree])).toEqual([['values.dns[2]', dns['dns']![2]]]);
  });

  it('names the place a problem is in the edit page’s words', () => {
    const draft = recordDraft(harborHr(), FIELD_TYPES);
    const sections = editSections(harborHr(), draft, FIELD_TYPES);
    const name = (path: string) => describePath(path, sections, draft);

    expect(name('values.environments[s1].ips[0]')).toEqual({ where: ['Environments', 'row 1'], label: 'IP address', section: 'environments' });
    expect(name('values.certificates[k1].expiresOn')).toEqual({ where: ['Certificates and secrets', 'Certificates', 'row 1'], label: 'Expires', section: 'certificatesAndSecrets' });
    expect(name('values.serviceNowCi.externalId')).toEqual({ where: ['Overview', 'ServiceNow CI'], label: 'ID', section: 'overview' });
    expect(name('values.vendorName')).toEqual({ where: ['Vendor'], label: 'Vendor name', section: 'vendor' });
    expect(name('ownerEmail')).toEqual({ where: ['Identity'], label: 'Owner', section: 'id-section' });
    expect(name('extraFields[0].key')).toEqual({ where: ['Added to this record'], label: 'Maintenance window', section: null });
    expect(name('extraFields[5].key')).toEqual({ where: ['Added to this record'], label: 'A field', section: null });
    expect(name('placement.parentComponentId')).toEqual({ where: [], label: 'placement.parentComponentId', section: null });
  });
});
