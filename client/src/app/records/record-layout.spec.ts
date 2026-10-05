import { FIELD_TYPES } from '../fields/field-types';
import { readingLayout as layOut } from './record-layout';
import type { RecordResponse } from '../api/types';
import { field, harbor, section } from './testing';

const readingLayout = (record: Pick<RecordResponse, 'layout' | 'values'>) => layOut(record, FIELD_TYPES);

describe('readingLayout', () => {
  it('shows every section with something in it, in order, leaving out pinned fields and setting empty ones aside', () => {
    const sections = readingLayout(harbor());

    expect(sections.map((s) => s.key)).toEqual(['overview', 'environments', 'supportContacts', 'vendor', 'certificatesAndSecrets', 'operations']);
    const overview = sections[0]!;
    expect(overview.groups.map((g) => g.kind)).toEqual(['lead']);
    const vendor = sections.find((s) => s.key === 'vendor')!;
    expect(vendor.groups).toHaveLength(1);
    expect(vendor.groups[0]!.kind === 'grid' && vendor.groups[0]!.fields.map((f) => f.field.key)).toEqual(['vendorName']);
    expect(vendor.empty.map((f) => f.field.key)).toEqual(['contractNumber', 'renewalDate']);
  });

  it('gives servers, contacts and plates a block of their own, named when the section holds more than one', () => {
    const sections = readingLayout(harbor());

    const environments = sections.find((s) => s.key === 'environments')!;
    expect(environments.groups).toEqual([expect.objectContaining({ kind: 'block', heading: null })]);
    expect(environments.count).toBe(2);
    const secrets = sections.find((s) => s.key === 'certificatesAndSecrets')!;
    expect(secrets.groups.map((g) => g.kind === 'block' && g.heading)).toEqual([null]);
    expect(secrets.empty.map((f) => f.field.key)).toEqual(['secrets']);
  });

  it('marks fields and sections added to this record only', () => {
    const operations = readingLayout(harbor()).find((s) => s.key === 'operations')!;

    expect(operations.local).toBe(true);
    expect(operations.groups[0]!.kind === 'grid' && operations.groups[0]!.fields[0]!.local).toBe(true);
  });

  it('keeps grid fields together until a block comes between them', () => {
    const [shown] = readingLayout({
      layout: [
        section('job', 'Job', [
          field('schedule', 'job', 'Schedule', 'text'),
          field('host', 'job', 'Host', 'hostName'),
          field('servers', 'job', 'Servers', 'list', { settings: { itemType: 'server' } }),
          field('notes', 'job', 'Notes', 'text', { settings: { multiline: true } }),
        ]),
      ],
      values: { schedule: 'Nightly', host: 'hrapp-p02', servers: [{ host: 'a' }], notes: 'Runs late on Sundays.' },
    });

    expect(shown!.groups.map((g) => g.kind)).toEqual(['grid', 'block', 'grid']);
    expect(shown!.groups[1]!.kind === 'block' && shown!.groups[1]!.heading).toBe('Servers');
    expect(shown!.groups[2]!.kind === 'grid' && shown!.groups[2]!.fields[0]!.layout).toBe('wide');
  });

  it('shows a value of an unknown type rather than hiding the section', () => {
    const [shown] = readingLayout({ layout: [section('extra', 'Extra', [field('beam', 'extra', 'Beam', 'hologram')])], values: { beam: { colour: 'blue' } } });

    expect(shown!.groups[0]!.kind === 'grid' && shown!.groups[0]!.fields[0]!.layout).toBe('wide');
  });
});
