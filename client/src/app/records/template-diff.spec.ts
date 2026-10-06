import type { TemplateVersion } from '../api/types';
import { FIELD_TYPES } from '../fields/field-types';
import { templateChanges, typeCode } from './template-diff';
import { harbor } from './testing';

function version(n: number, sections: [string, string, number][], fields: Partial<TemplateVersion['fields'][number]>[]): TemplateVersion {
  return {
    templateId: 't-vended',
    version: n,
    createdAt: '2026-10-01T00:00:00Z',
    createdBy: 'Administrator',
    sections: sections.map(([key, title, order]) => ({ key, title, order })),
    fields: fields.map((f, i) => ({ key: 'k', section: 'vendor', label: 'L', type: 'text', settings: null, help: null, required: false, order: 10 + i, pinned: false, ...f })),
  };
}

describe('templateChanges', () => {
  const v1 = version(1, [['vendor', 'Vendor', 40], ['license', 'License and contract', 50]], [
    { key: 'vendorName', label: 'Vendor name' },
    { key: 'renewalDate', label: 'Renewal date', type: 'date' },
    { key: 'escalationNotes', label: 'Escalation notes' },
    { key: 'licenseCount', section: 'license', label: 'License count', type: 'number' },
    { key: 'licenseNotes', section: 'license', label: 'Notes' },
    { key: 'contractNumber', label: 'Contract number' },
  ]);
  const v2 = version(2, [['vendor', 'Vendor', 40], ['license', 'License and contract', 50], ['operations', 'Operations', 70]], [
    { key: 'vendorName', label: 'Vendor', required: true },
    { key: 'renewalDate', section: 'license', label: 'Renewal date', type: 'date' },
    { key: 'escalationNotes', label: 'Escalation path', help: 'Keep it to one line.' },
    { key: 'contractNumber', label: 'Contract number', type: 'externalReference' },
    { key: 'vendorStatusPage', label: 'Vendor status page', type: 'url', help: 'Where vendor outages are posted.' },
    { key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window' },
    { key: 'longDescription', section: 'overview', label: 'Summary', type: 'richText' },
  ]);
  const record = harbor({
    values: {
      ...harbor().values,
      vendorName: 'Northwind Cloud Systems',
      renewalDate: '2027-06-30',
      escalationNotes: 'Tier 2, then the account manager.',
      licenseCount: 2100,
      contractNumber: 'NW-22-0193',
      maintenanceWindow: 'Sundays 02:00–04:00 Central',
    },
    extraFields: [{ key: 'maintenanceWindow', section: 'operations', label: 'Maintenance window', type: 'text', settings: null, help: null, required: false, order: 10, pinned: false }],
  });
  const changes = templateChanges(record, v1, v2, FIELD_TYPES);

  it('lists the fields added, and what each does to the record', () => {
    expect(changes.added.map((c) => [c.label, c.section, c.newSection, c.effect.label, c.effect.text, c.effect.value])).toEqual([
      ['Vendor status page', 'Vendor', false, 'Starts empty', 'Where vendor outages are posted.', null],
      ['Maintenance window', 'Operations', true, 'Takes over Harbor HR’s own field', 'Harbor HR already has a Maintenance window field of its own. It becomes this template field, and its value stays:', 'Sundays 02:00–04:00 Central'],
    ]);
  });

  it('lists the fields removed: a value moves to the record, an empty field simply goes', () => {
    expect(changes.removed.map((c) => [c.label, c.effect.kind, c.effect.text, c.effect.value])).toEqual([
      ['License count', 'move', 'Its value stays in License and contract, as a field added to Harbor HR only:', '2100'],
      ['Notes', 'fill', 'Empty on Harbor HR, so the field simply goes.', null],
    ]);
  });

  it('lists the fields changed with what changed, core fields compared with their defaults', () => {
    expect(changes.changed.map((c) => [c.label, c.attributes.map((a) => `${a.name}: ${a.before} → ${a.after}`), c.effect.label, c.effect.text, c.effect.value])).toEqual([
      ['Vendor', ['Label: Vendor name → Vendor', 'Required: No → Yes'], 'Value stays', 'Harbor HR has a value, so the new requirement is already met:', 'Northwind Cloud Systems'],
      ['Renewal date', ['Section: Vendor → License and contract'], 'Value stays', 'It shows under License and contract instead:', 'Jun 30, 2027'],
      ['Escalation path', ['Label: Escalation notes → Escalation path', 'Help: None → Keep it to one line.'], 'Value stays', 'Harbor HR’s value keeps its place under the new label.', null],
      ['Contract number', ['Type: Text → Reference'], 'Moves to this record only', 'The new type can’t hold the current value, so it moves to a field added to Harbor HR only, and the template field starts empty:', 'NW-22-0193'],
      ['Summary', ['Label: Long description → Summary'], 'Value stays', 'Harbor HR’s value keeps its place under the new label.', null],
    ]);
    expect(changes.moving).toBe(2);
  });

  it('compares lists by their items and tables by their columns, as the server does', () => {
    const list = (itemType: string) => ({ type: 'list', settings: { itemType } });
    const table = (...columns: [string, string][]) => ({ type: 'table', settings: { columns: columns.map(([key, type]) => ({ key, label: key, type })) } });
    const before = version(1, [['vendor', 'Vendor', 40]], [{ key: 'hosts', label: 'Hosts', ...list('hostName') }, { key: 'ports', label: 'Ports', ...table(['port', 'number'], ['use', 'text']) }]);
    const after = version(2, [['vendor', 'Vendor', 40]], [
      { key: 'hosts', label: 'Hosts', ...list('server') },
      { key: 'ports', label: 'Ports', ...table(['port', 'number'], ['use', 'text'], ['owner', 'text']) },
      { key: 'peers', label: 'Peers', ...list('server') },
    ]);
    const own = { key: 'peers', section: 'vendor', label: 'Peers', type: 'list', settings: { itemType: 'text' }, help: null, required: false, order: 10, pinned: false };
    const changes = templateChanges(harbor({ values: { hosts: ['hr-app-01'], ports: [{ id: 'r1', port: 443 }], peers: ['a'] }, extraFields: [own] }), before, after, FIELD_TYPES);

    expect(changes.changed.map((c) => [c.label, c.attributes.map((a) => `${a.name}: ${a.before} → ${a.after}`), c.effect.kind])).toEqual([['Hosts', ['Type: List · Host name → List · Server'], 'move']]);
    expect(changes.added.map((c) => [c.label, c.effect.kind])).toEqual([['Peers', 'move']]);
  });

  it('names types as the notice prints them', () => {
    expect([typeCode('richText'), typeCode('url'), typeCode('externalReference')]).toEqual(['RICH TEXT', 'URL', 'REFERENCE']);
  });
});
