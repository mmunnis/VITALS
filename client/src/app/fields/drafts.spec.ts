import { TestBed } from '@angular/core/testing';
import { booleanDraft, cleanValue, copyDraft, ipsDraft, newId, numberDraft, objectDraft, sameValue, textDraft } from './drafts';
import { PendingSecrets } from './edit-context';
import type { FieldShape } from './field-type';
import { FIELD_TYPES, UNKNOWN_FIELD_TYPE } from './field-types';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;

describe('drafts', () => {
  it('gives new values a random id of their own', () => {
    const a = newId();
    expect(a).toMatch(GUID);
    expect(newId()).not.toBe(a);
  });

  it('holds texts, numbers and yes-or-no values the way their inputs do', () => {
    expect(textDraft(null)).toBe('');
    expect(textDraft(undefined)).toBe('');
    expect(textDraft(' Northwind ')).toBe(' Northwind ');
    expect(textDraft(2100)).toBe('2100');
    expect(numberDraft(2100)).toBe(2100);
    expect(numberDraft('42')).toBe(42);
    expect(numberDraft('')).toBeNull();
    expect(numberDraft('lots')).toBeNull();
    expect(booleanDraft(false)).toBe(false);
    expect(booleanDraft('yes')).toBeNull();
    expect(ipsDraft(['10.20.4.11', '10.20.4.12'])).toBe('10.20.4.11, 10.20.4.12');
    expect(ipsDraft('10.0.0.1 10.0.0.2')).toBe('10.0.0.1 10.0.0.2');
    expect(ipsDraft(null)).toBe('');
  });

  it('fills an object value’s parts and keeps its id and anything else it carries', () => {
    expect(objectDraft({ id: 'c-1', name: 'HRIS Team', hasStoredValue: true }, ['name', 'role'])).toEqual({
      id: 'c-1',
      name: 'HRIS Team',
      role: '',
      hasStoredValue: true,
    });
    expect(objectDraft(null, ['url', 'label'])).toEqual({ id: expect.stringMatching(GUID), url: '', label: '' });
  });

  it('sends nothing for blank text, empty objects, empty items and empty lists', () => {
    expect(cleanValue('  ')).toBeNull();
    expect(cleanValue(' x ')).toBe(' x ');
    expect(cleanValue({ id: 'u-1', url: '', label: ' ' })).toBeNull();
    expect(cleanValue({ id: 'u-1', url: 'https://x.example', label: '' })).toEqual({ id: 'u-1', url: 'https://x.example' });
    expect(cleanValue([{ id: 'a', host: '' }, { id: 'b', host: 'h' }])).toEqual([{ id: 'b', host: 'h' }]);
    expect(cleanValue([{ id: 'a', host: '' }])).toBeNull();
    expect(cleanValue({ id: 's-1', name: 'svc', hasStoredValue: true })).toEqual({ id: 's-1', name: 'svc' });
    expect(cleanValue({ attachmentIds: [] })).toBeNull();
  });

  it('keeps 0 and false, which are values', () => {
    expect(cleanValue(0)).toBe(0);
    expect(cleanValue(false)).toBe(false);
    expect(cleanValue(null)).toBeNull();
    expect(cleanValue(undefined)).toBeNull();
    expect(cleanValue(Number.NaN)).toBeNull();
  });

  it('compares what drafts send, whatever the order of their parts', () => {
    expect(sameValue({ id: '1', a: 'x', b: '' }, { b: null, a: 'x', id: '1' })).toBe(true);
    expect(sameValue('', null)).toBe(true);
    expect(sameValue([{ id: '1', host: 'a' }, { id: '2', host: 'b' }], [{ id: '2', host: 'b' }, { id: '1', host: 'a' }])).toBe(false);
    expect(sameValue('a', 'a ')).toBe(false);
  });

  it('copies a draft so that changing the copy leaves the original alone', () => {
    const original = { values: { list: [{ id: '1', host: 'a' }] } };
    const copy = copyDraft(original);
    copy.values.list[0]!.host = 'b';
    expect(original.values.list[0]!.host).toBe('a');
  });
});

describe('each type’s draft', () => {
  const draft = (type: string, value: unknown, settings: Record<string, unknown> | null = null) => {
    const field: FieldShape = { key: 'f', label: 'F', type, settings };
    return (FIELD_TYPES[type] ?? UNKNOWN_FIELD_TYPE).toDraft(value, field, FIELD_TYPES);
  };

  it.each([
    ['text', null, ''],
    ['richText', '<p>Hi</p>', '<p>Hi</p>'],
    ['number', 5, 5],
    ['date', null, ''],
    ['checkbox', true, true],
    ['ipAddress', '10.0.0.1', '10.0.0.1'],
    ['hostName', null, ''],
  ])('%s holds %j as %j', (type, value, expected) => {
    expect(draft(type, value)).toEqual(expected);
  });

  it('reads a plain string as a link’s address', () => {
    expect(draft('url', 'https://portal.example')).toEqual({ id: expect.stringMatching(GUID), url: 'https://portal.example', label: '' });
  });

  it('fills every part of the object types', () => {
    expect(draft('server', { id: 's', host: 'h', ips: ['1.1.1.1'], aliases: ['a.example', 7] })).toEqual({ id: 's', host: 'h', platform: '', ips: '1.1.1.1', aliases: ['a.example'], role: '', environment: '', url: '', notes: '' });
    expect(draft('contact', { id: 'c', name: 'Dana', isInternal: true })).toEqual({ id: 'c', name: 'Dana', role: '', phone: '', email: '', directoryUrl: '', isInternal: true });
    expect(draft('externalReference', null)).toEqual({ id: expect.stringMatching(GUID), source: '', externalId: '', name: '', url: '' });
    expect(draft('attachment', null)).toEqual({ attachmentIds: [] });
    expect(draft('secret', { id: 's', name: 'svc', hasStoredValue: true })).toMatchObject({ id: 's', name: 'svc', hasStoredValue: true, location: '' });
  });

  it('makes a list’s items drafts of its item type, and keeps a list of an unknown type as it is', () => {
    expect(draft('list', [{ id: 'u', url: 'https://a.example' }], { itemType: 'url' })).toEqual([{ id: 'u', url: 'https://a.example', label: '' }]);
    expect(draft('list', ['a', null], { itemType: 'text' })).toEqual(['a', '']);
    expect(draft('list', [{ x: 1 }], { itemType: 'hologram' })).toEqual([{ x: 1 }]);
    expect(draft('list', null, { itemType: 'text' })).toEqual([]);
  });

  it('gives each table row an id and every column’s cell, and keeps a table with an unknown column as it is', () => {
    const columns = [
      { key: 'port', label: 'Port', type: 'number' },
      { key: 'host', label: 'Host', type: 'hostName' },
    ];
    expect(draft('table', [{ port: 443 }], { columns })).toEqual([{ id: expect.stringMatching(GUID), port: 443, host: '' }]);
    expect(draft('table', [{ id: 'r', x: 1 }], { columns: [{ key: 'x', label: 'X', type: 'hologram' }] })).toEqual([{ id: 'r', x: 1 }]);
  });

  it('keeps a value of a type it doesn’t know as it is', () => {
    expect(draft('hologram', { anything: true })).toEqual({ anything: true });
    expect(draft('hologram', undefined)).toBeNull();
  });
});

describe('PendingSecrets', () => {
  it('keeps typed values until they are stored, refused or discarded', () => {
    const secrets = TestBed.runInInjectionContext(() => new PendingSecrets());
    secrets.type('secrets', 'ABC', 'p@ss');
    expect(secrets.get('secrets', 'abc')).toEqual({ fieldKey: 'secrets', valueId: 'ABC', value: 'p@ss', state: 'typed', problem: null });
    expect(secrets.unsent()).toHaveLength(1);

    secrets.failed('secrets', 'ABC', 'The server had a problem (error 500).');
    expect(secrets.get('secrets', 'ABC')).toMatchObject({ state: 'failed', value: 'p@ss', problem: 'The server had a problem (error 500).' });

    secrets.stored('secrets', 'ABC');
    expect(secrets.get('secrets', 'ABC')).toMatchObject({ state: 'stored', value: '' });
    expect(secrets.unsent()).toEqual([]);

    secrets.type('secrets', 'def', 'x');
    secrets.type('secrets', 'def', '');
    expect(secrets.get('secrets', 'def')).toBeUndefined();

    secrets.type('secrets', 'g', 'y');
    secrets.keep((fieldKey, valueId) => valueId !== 'g');
    expect(secrets.get('secrets', 'g')).toBeUndefined();

    secrets.discard();
    expect(secrets.all()).toEqual([]);
  });
});
