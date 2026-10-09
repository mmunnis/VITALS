import {
  addField,
  addSection,
  allFields,
  aspects,
  changesSince,
  fieldMark,
  goneFields,
  keyFromLabel,
  moveField,
  moveFieldTo,
  moveSection,
  placeProblems,
  problemWhere,
  putBack,
  removeField,
  removeSection,
  renameSection,
  sectionMark,
  toDefinition,
  toModel,
  updateField,
} from './draft-model';
import { PUBLISHED, V3, V4_DRAFT, field } from './testing';

describe('the draft model', () => {
  const keys = (model: ReturnType<typeof toModel>) => model.sections.map((s) => `${s.key}: ${s.fields.map((f) => f.key).join(' ')}`);

  it('reads a definition by its orders and saves it with orders 10, 20, …', () => {
    const model = toModel({
      sections: [{ key: 'vendor', title: 'Vendor', order: 60 }, { key: 'overview', title: 'Overview', order: 10 }],
      fields: [field('b', 'B', { order: 20 }), field('a', 'A', { order: 15 }), field('d', 'D', { section: 'overview', help: 'Shown below.' })],
    });

    expect(keys(model)).toEqual(['overview: d', 'vendor: a b']);
    const saved = toDefinition(model);
    expect(saved.sections).toEqual([{ key: 'overview', title: 'Overview', order: 10 }, { key: 'vendor', title: 'Vendor', order: 20 }]);
    expect(saved.fields.map((f) => [f.key, f.section, f.order, f.help])).toEqual([['d', 'overview', 10, 'Shown below.'], ['a', 'vendor', 10, null], ['b', 'vendor', 20, null]]);
    expect(saved.sent).toEqual({ sections: ['overview', 'vendor'], fields: ['f:d', 'f:a', 'f:b'] });
  });

  it('keeps a field whose section is missing under a section of that key', () => {
    const model = toModel({ sections: [], fields: [field('a', 'A', { section: 'lost' })] });

    expect(model.sections).toEqual([{ key: 'lost', title: '', fields: [expect.objectContaining({ key: 'a' })] }]);
  });

  it('moves sections and fields, and a field to the end of another section', () => {
    const model = toModel(V3);

    expect(keys(moveSection(model, 'vendor', -1)).slice(2, 4)).toEqual(['vendor: vendorName escalationNotes', 'supportContacts: supportContacts']);
    expect(moveSection(model, 'overview', -1)).toBe(model);
    expect(keys(moveField(model, 'f:vendorName', 1))[3]).toBe('vendor: escalationNotes vendorName');
    expect(moveField(model, 'f:vendorName', -1)).toBe(model);
    expect(keys(moveFieldTo(model, 'f:vendorName', 'license')).slice(3)).toEqual(['vendor: escalationNotes', 'license: licenseCount licenseNotes vendorName']);
  });

  it('adds, renames and removes sections; core sections and sections with fields stay', () => {
    const model = toModel(V3);
    const { model: added, key } = addSection(model);

    expect(key).toBe('section');
    expect(added.sections.at(-1)).toEqual({ key: 'section', title: '', fields: [] });
    expect(addSection(added, 'Operations').key).toBe('operations');
    expect(renameSection(added, 'section', 'Operations').sections.at(-1)!.title).toBe('Operations');
    expect(removeSection(added, 'section').sections).toHaveLength(5);
    expect(removeSection(model, 'vendor')).toBe(model);
    expect(removeSection(toModel({ sections: [{ key: 'overview', title: 'Overview', order: 10 }], fields: [] }), 'overview').sections).toHaveLength(1);
  });

  it('adds, changes and removes fields; a new key avoids every published one', () => {
    const model = toModel(V3);
    const added = addField(model, 'vendor', { id: 'n1', key: 'escalationContacts', label: 'Escalation contacts', type: 'list', settings: { itemType: 'contact' }, help: '', required: false, pinned: false });

    expect(keys(added)[3]).toBe('vendor: vendorName escalationNotes escalationContacts');
    expect(updateField(added, 'n1', { required: true }).sections[3]!.fields[2]!.required).toBe(true);
    expect(keys(removeField(added, 'n1'))[3]).toBe('vendor: vendorName escalationNotes');
    expect(keyFromLabel(removeField(model, 'f:licenseNotes'), null, 'License notes', PUBLISHED)).toBe('licenseNotes2');
    expect(keyFromLabel(model, 'f:vendorName', 'Vendor name')).toBe('vendorName');
  });

  it('holds a removed field in place until it is put back', () => {
    const model = toModel(V4_DRAFT);

    const gone = goneFields(model, V3);
    expect(gone.map((f) => f.key)).toEqual(['licenseNotes']);
    const back = putBack(model, gone[0]!);
    expect(keys(back)[4]).toBe('license: licenseCount licenseNotes');
    expect(goneFields(back, V3)).toEqual([]);
  });

  it('says what changed since the version the draft started from', () => {
    const model = toModel(V4_DRAFT);
    const [escalation, contacts, count] = [allFields(model)[4]!, allFields(model)[5]!, allFields(model)[6]!];

    expect(aspects(escalation.field, 'vendor', V3)).toEqual(['renamed from “Escalation notes”', 'text settings']);
    expect(fieldMark(escalation.field, 'vendor', V3)).toBe('changed');
    expect(fieldMark(contacts.field, 'vendor', V3)).toBe('new');
    expect(fieldMark(contacts.field, 'vendor', null)).toBeNull();
    expect(fieldMark(allFields(model)[3]!.field, 'vendor', V3)).toBeNull();
    expect(aspects(count.field, 'vendor', V3)).toEqual(['moved from License and contract', 'number settings']);
    expect(sectionMark({ key: 'operations', title: 'Operations', fields: [] }, V3)).toBe('new');
    expect(sectionMark({ key: 'vendor', title: 'Supplier', fields: [] }, V3)).toBe('renamed');
    expect(changesSince(model, V3)).toEqual([
      { where: 'Vendor', what: 'Escalation path: renamed from “Escalation notes”, text settings' },
      { where: 'Vendor', what: 'Escalation contacts: added' },
      { where: 'License and contract', what: 'License count: number settings' },
      { where: 'License and contract', what: 'Notes: removed' },
    ]);
    expect(changesSince(model, null)).toEqual([]);
  });

  it('treats settings that say the same as the same', () => {
    const model = updateField(toModel(V3), 'f:licenseCount', { settings: { min: 0, max: null } });

    expect(aspects(allFields(model).find((f) => f.field.key === 'licenseCount')!.field, 'license', V3)).toEqual([]);
  });

  it('places the draft’s problems on the sections and fields they are about, and says where they are', () => {
    const model = toModel(V4_DRAFT);
    const sent = toDefinition(model).sent;

    const placed = placeProblems(
      [
        { path: 'sections[4].title', message: 'Enter a section title.' },
        { path: 'fields[6].settings.min', message: 'The minimum must not be greater than the maximum.' },
        { path: 'fields[5].settings.columns[2].label', message: 'Enter a column label.' },
        { path: 'definition', message: 'Add a template definition.' },
      ],
      sent,
    );

    expect(placed.map((p) => [p.section, p.field, p.at])).toEqual([['license', null, 'title'], [null, 'f:licenseCount', 'settings.min'], [null, 'f:escalationContacts', 'settings.columns[2].label'], [null, null, 'definition']]);
    expect(placed.map((p) => problemWhere(p, model))).toEqual([
      'License and contract › Title',
      'License and contract › License count › Smallest',
      'Vendor › Escalation contacts › Column 3',
      'definition',
    ]);
  });
});
