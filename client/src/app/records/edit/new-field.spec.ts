import { keyFor, newFieldDefinition } from './new-field';

describe('a new record-only field', () => {
  it('gets a key made from its label, unique on the record', () => {
    expect(keyFor('Maintenance window', new Set())).toBe('maintenanceWindow');
    expect(keyFor('  RTO (hours)', new Set())).toBe('rtoHours');
    expect(keyFor('2nd site', new Set())).toBe('ndSite');
    expect(keyFor('Café hours', new Set())).toBe('cafeHours');
    expect(keyFor('***', new Set())).toBe('field');
    expect(keyFor('Notes', new Set(['notes', 'notes2']))).toBe('notes3');
    expect(keyFor('x'.repeat(80), new Set())).toHaveLength(64);
  });

  it('goes last in an existing section, or in a new section last on the page', () => {
    const existing = {
      fieldKeys: new Set(['vendorName', 'notes']),
      sectionKeys: new Set(['vendor', 'operations', 'networks']),
      sections: [
        { key: 'vendor', order: 40, fieldOrders: [10, 20] },
        { key: 'operations', order: 90, fieldOrders: [10] },
      ],
    };

    expect(newFieldDefinition({ type: 'text', label: 'Notes', help: ' ', section: 'vendor', sectionTitle: '', itemType: '', columns: [] }, existing)).toEqual({
      field: { key: 'notes2', section: 'vendor', label: 'Notes', type: 'text', settings: null, help: null, required: false, order: 30, pinned: false },
      section: null,
    });

    expect(
      newFieldDefinition(
        { type: 'table', label: 'Firewall rules', help: 'Open ports.', section: '', sectionTitle: ' Network ', itemType: '', columns: [{ label: 'Port', type: 'number' }, { label: 'Port', type: 'text' }, { label: 'Id', type: 'text' }] },
        existing,
      ),
    ).toEqual({
      field: {
        key: 'firewallRules', section: 'network', label: 'Firewall rules', type: 'table', help: 'Open ports.', required: false, order: 10, pinned: false,
        settings: { columns: [{ key: 'port', label: 'Port', type: 'number' }, { key: 'port2', label: 'Port', type: 'text' }, { key: 'id2', label: 'Id', type: 'text' }] },
      },
      section: { key: 'network', title: 'Network', order: 100 },
    });

    // A section of the record's own that the page doesn't show (it has no fields) still has its key.
    expect(newFieldDefinition({ type: 'text', label: 'Peer', help: '', section: '', sectionTitle: 'Networks', itemType: '', columns: [] }, existing).section?.key).toBe('networks2');

    expect(newFieldDefinition({ type: 'list', label: 'Repositories', help: '', section: 'vendor', sectionTitle: '', itemType: 'url', columns: [] }, existing).field.settings).toEqual({ itemType: 'url' });
  });
});
