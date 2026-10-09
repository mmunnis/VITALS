import { TestBed } from '@angular/core/testing';
import { FIELD_TYPE_REGISTRY } from '../../fields/field-type';
import { provideFieldTypes } from '../../fields/field-types';
import type { AttributeChange } from './field-changes';
import { type ReviewContext, type ReviewRow, mergeRows, reviewChanges } from './review-model';
import { REVIEW_BASE, SAMS_V4, field, reviewOf } from './testing';

const LABELS: Readonly<Record<string, string>> = { 'depends-on': 'Depends on', 'integrates-with': 'Integrates with' };

describe('reviewChanges', () => {
  let context: ReviewContext;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes()] });
    context = { linkLabel: (code) => LABELS[code] ?? code, types: TestBed.inject(FIELD_TYPE_REGISTRY) };
  });

  const said = (row: ReviewRow) => ({
    row: `${row.mark} ${row.code} ${row.label} · ${row.meta.join(' · ')}${row.keyStays ? ` · key ${row.key} stays` : ''}`,
    attributes: row.attributes.map((a: AttributeChange) => `${a.name}: ${a.before} → ${a.after.map((p) => (p.fresh ? `[${p.text}]` : p.text)).join('')}`),
    effects: row.effects.map((e) => `${e.kind} ${e.label}${e.text ? `: ${e.text}` : ''}${e.value ? ` ${e.value}` : ''}`),
  });

  it('heads the notice with what the draft adds, removes and changes, and who is offered it', () => {
    const changes = reviewChanges(reviewOf(), context);

    expect(changes.cells.map((c) => `${c.label} ${c.count} ${c.note}`)).toEqual([
      'Fields added 4 2 in a new section, Operations',
      'Fields removed 1 2 systems have a value; they keep it',
      'Fields changed 4 1 renamed, 1 moved, 3 with new settings',
      'Systems offered it 7 5 on v3, 2 on v2',
    ]);
    expect(changes.newSection).toBe('Operations, after License and contract');
  });

  it('says what each added field starts as, and what it takes over', () => {
    expect(reviewChanges(reviewOf(), context).added.map(said)).toEqual([
      { row: 'add LIST Escalation contacts · Vendor · list of contacts', attributes: [], effects: ['fill Starts empty: An empty list, until each system’s editor adds contacts.'] },
      { row: 'add TBL License entitlements · License and contract · Module, Seats, Renews', attributes: [], effects: ['fill Starts empty: A table with no rows.'] },
      {
        row: 'add TXT Maintenance window · Operations · pinned · up to 120 characters',
        attributes: [],
        effects: [
          'keep Takes over Harbor HR’s own field: Harbor HR already has a field of its own with this key. When Harbor HR takes the update, it becomes this field and keeps its value: Sundays 02:00–04:00 Central (vendor-managed)',
          'fill Starts empty on the other 6',
        ],
      },
      { row: 'add LINK Sign-in provider · Operations · Depends on or Integrates with', attributes: [], effects: ['fill Starts empty: It doesn’t read the systems’ existing links; editors choose the system.'] },
    ]);
  });

  it('says which records keep a removed field’s value', () => {
    expect(reviewChanges(reviewOf(), context).removed.map(said)).toEqual([
      {
        row: 'del TXT Notes · License and contract',
        attributes: [],
        effects: ['move Moves to those records only: Harbor HR and Keystone Access have a value. Each keeps it, in License and contract, as a field of its own.', 'fill Nothing to keep on the other 5'],
      },
    ]);
  });

  it('says what changed on each field, and that values stay or are fixed afterwards', () => {
    expect(reviewChanges(reviewOf(), context).changed.map(said)).toEqual([
      { row: 'chg LIST Servers · Environments · core field', attributes: ['Columns: Host name, IP addresses, role, environment, URL, notes → Host name, [DNS aliases], IP addresses, role, environment, URL, notes'], effects: ['fill New column starts empty: Each server gets an empty DNS aliases cell. Nothing moves.'] },
      {
        row: 'chg TXT Escalation path · Vendor · key escalationNotes stays',
        attributes: ['Label: Escalation notes → Escalation path', 'Help: None → The order to escalate in, and who decides.', 'Longest: 4,000 → 500 characters'],
        effects: ['keep Values stay, under the new label', 'fix 1 value to fix afterwards: Courtroom Recording’s breaks a new rule: Use at most 500 characters. It’s kept as it is, and after the update its edit page asks for it to be fixed.'],
      },
      { row: 'chg NUM License count · License and contract', attributes: ['Range: 0 or more → 0 to 50,000'], effects: ['keep Values stay: Every value fits the new settings.'] },
      { row: 'chg DATE Renewal date · Watched', attributes: ['Section: Vendor → License and contract'], effects: ['keep Values stay: They show under License and contract instead, and reminders carry on.'] },
    ]);
  });

  it('reviews a new template’s first version as fields that start empty', () => {
    const draft = { sections: REVIEW_BASE.sections, fields: [field('vendorName', 'Vendor name', { help: 'Who sells it.', required: true })] };
    const changes = reviewChanges(reviewOf({ fromVersion: 0, toVersion: 1, base: null, draft, fields: [], template: { ...reviewOf().template, currentVersion: 0, records: [] } }), context);

    expect(changes.cells.map((c) => `${c.label} ${c.count} ${c.note}`)).toEqual(['Fields added 1 In 5 sections', 'Fields removed 0 None', 'Fields changed 0 None', 'Systems offered it 0 None yet']);
    expect(changes.added.map(said)).toEqual([{ row: 'add TXT Vendor name · Vendor · required', attributes: [], effects: ['fill Starts empty: Who sells it.'] }]);
    expect(changes.newSection).toBeNull();
  });
});

describe('mergeRows', () => {
  let context: ReviewContext;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideFieldTypes()] });
    context = { linkLabel: (code) => code, types: TestBed.inject(FIELD_TYPE_REGISTRY) };
  });

  it('says what the newer version changed, and what bringing it in does to the draft', () => {
    const rows = mergeRows(reviewOf({ newer: SAMS_V4 }), SAMS_V4, context);

    expect(rows.map((r) => [r.mark, r.label, r.meta.join(' · '), r.attributes.map((a) => `${a.name}: ${a.before} → ${a.after.map((p) => p.text).join('')}`), r.effects.map((e) => `${e.kind} ${e.label}: ${e.text}`)])).toEqual([
      ['chg', 'License count', 'License and contract', ['Help: None → Named users. Count shared kiosk accounts once.'], ['keep Both kept: You changed its range and Sam its help text. Your draft takes Sam’s help text and keeps your range.']],
      ['add', 'Data classification', 'Overview', [], ['fix Not in your draft: Publishing your draft as it is would remove it again. Bringing version 4 in adds it to your draft.']],
    ]);
  });

  it('says when the draft keeps its own change, or would undo theirs', () => {
    const newer = {
      ...SAMS_V4,
      notes: [
        { key: 'licenseCount', isSection: false, change: 'changed' as const, theirParts: ['settings.max'], kept: ['settings.max'], keptAll: false },
        { key: 'vendorName', isSection: false, change: 'changed' as const, theirParts: ['label', 'order'], kept: [], keptAll: false },
        { key: 'licenseNotes', isSection: false, change: 'removed' as const, theirParts: [], kept: [], keptAll: true },
      ],
    };

    expect(mergeRows(reviewOf({ newer }), newer, context).map((r) => r.effects.map((e) => `${e.label}: ${e.text}`))).toEqual([
      ['Yours kept: You changed its range too. Your draft keeps yours.'],
      ['Not in your draft: Publishing your draft as it is would undo it. Bringing version 4 in takes Sam’s label.'],
      ['Kept in your draft: You changed it, so your draft keeps it. Remove it yourself if it should go.'],
    ]);
  });
});
