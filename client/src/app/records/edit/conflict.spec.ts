import { FIELD_TYPES } from '../../fields/field-types';
import { harbor } from '../testing';
import { differences, merge } from './conflict';
import { type RecordDraft, editSections, recordDraft } from './edit-model';
import { summaryLines, wordDiff } from './summaries';

const field = (type: string, settings: Record<string, unknown> | null = null) => ({ key: 'f', label: 'F', type, settings });

describe('summaries of values', () => {
  it('put each type in a few plain lines', () => {
    expect(summaryLines(field('text'), '  ', FIELD_TYPES)).toEqual([]);
    expect(summaryLines(field('date'), '2027-06-30', FIELD_TYPES)).toEqual(['Jun 30, 2027']);
    expect(summaryLines(field('checkbox'), false, FIELD_TYPES)).toEqual(['No']);
    expect(summaryLines(field('richText'), '<p>One  two.</p><ul><li><p>Three</p></li></ul>', FIELD_TYPES)).toEqual(['One two.', 'Three']);
    expect(summaryLines(field('url'), { id: 'u', url: 'https://x.example', label: 'Portal' }, FIELD_TYPES)).toEqual(['Portal (https://x.example)']);
    expect(summaryLines(field('list', { itemType: 'contact' }), [{ id: 'c', name: 'Dana Whitfield', role: 'System owner', phone: 'x4412' }, { id: 'd', name: '' }], FIELD_TYPES)).toEqual([
      'Dana Whitfield · System owner · x4412',
    ]);
    expect(summaryLines(field('table', { columns: [{ key: 'p', label: 'Port', type: 'number' }, { key: 'h', label: 'Host', type: 'hostName' }] }), [{ id: 'r', p: 443 }], FIELD_TYPES)).toEqual(['443 · —']);
    expect(summaryLines(field('hologram'), { a: 1 }, FIELD_TYPES)).toEqual(['{"a":1}']);
  });

  it('mark the words one side has that the other doesn’t', () => {
    expect(wordDiff('Sundays 02:00–06:00 Central (vendor-managed, extended through December)', 'Sundays 01:00–05:00 Central (vendor-managed)')).toEqual([
      { text: 'Sundays ', changed: false },
      { text: '02', changed: true },
      { text: ':00–', changed: false },
      { text: '06', changed: true },
      { text: ':00 Central (vendor-managed', changed: false },
      { text: ', extended through December', changed: true },
      { text: ')', changed: false },
    ]);
    expect(wordDiff('same', 'same')).toEqual([{ text: 'same', changed: false }]);
  });
});

describe('someone else’s changes beside yours', () => {
  function drafts() {
    const record = harbor();
    const base = recordDraft(record, FIELD_TYPES);
    const mine: RecordDraft = structuredClone(base);
    const theirs: RecordDraft = structuredClone(base);
    return { record, base, mine, theirs };
  }

  it('sorts the fields that differ by who changed them, and leaves out what both changed the same way', () => {
    const { record, base, mine, theirs } = drafts();
    mine.values['vendorName'] = 'Northwind LLC';
    theirs.values['vendorName'] = 'Northwind Inc.';
    theirs.values['renewalDate'] = '2028-06-30';
    mine.ownerEmail = 'dana@riverton.example';
    mine.values['contractNumber'] = 'NW-1';
    theirs.values['contractNumber'] = 'NW-1';
    const sections = editSections(record, mine, FIELD_TYPES);

    expect(differences(base, mine, theirs, { mine: sections, theirs: sections }, FIELD_TYPES)).toEqual([
      { key: 'column-owner', label: 'Owner', section: 'Identity', changedBy: 'mine', base: ['Dana Whitfield · dana.whitfield@riverton.example'], mine: ['Dana Whitfield · dana@riverton.example'], theirs: ['Dana Whitfield · dana.whitfield@riverton.example'] },
      { key: 'vendorName', label: 'Vendor name', section: 'Vendor', changedBy: 'both', base: ['Northwind Cloud Systems'], mine: ['Northwind LLC'], theirs: ['Northwind Inc.'] },
      { key: 'renewalDate', label: 'Renewal date', section: 'Vendor', changedBy: 'theirs', base: [], mine: [], theirs: ['Jun 30, 2028'] },
    ]);
  });

  it('saves their record with your chosen values and the fields you added', () => {
    const { base, mine, theirs } = drafts();
    mine.values['vendorName'] = 'Northwind LLC';
    mine.ownerEmail = 'dana@riverton.example';
    theirs.values['vendorName'] = 'Northwind Inc.';
    theirs.values['renewalDate'] = '2028-06-30';
    mine.extraFields = [{ key: 'rto', section: 'vendor', label: 'Recovery time', type: 'text', settings: null, help: null, required: false, order: 90, pinned: false }];
    mine.values['rto'] = '4 hours';

    const result = merge(base, mine, theirs, new Map([['vendorName', 'mine'], ['renewalDate', 'theirs'], ['column-owner', 'mine']]));

    expect(result.values['vendorName']).toBe('Northwind LLC');
    expect(result.values['renewalDate']).toBe('2028-06-30');
    expect(result.ownerEmail).toBe('dana@riverton.example');
    expect(result.extraFields.map((f) => f.key)).toEqual(['rto']);
    expect(result.values['rto']).toBe('4 hours');
  });

  it('tells a field keyed like a column from the column', () => {
    const { base, mine, theirs } = drafts();
    base.values['owner'] = 'IT';
    mine.values['owner'] = 'Finance';
    mine.ownerName = 'Priya Raman';
    theirs.values['owner'] = 'HR';

    const result = merge(base, mine, theirs, new Map([['owner', 'mine']]));

    expect(result.values['owner']).toBe('Finance');
    expect(result.ownerName).toBe(theirs.ownerName);
  });
});
