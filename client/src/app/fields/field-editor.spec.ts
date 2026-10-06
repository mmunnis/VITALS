import { type Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EditContext } from './edit-context';
import { UnknownEditor } from './editors/unknown';
import { FIELD_TYPE_REGISTRY, type FieldTypes } from './field-type';
import { FIELD_TYPES } from './field-types';
import { TestEditContext, renderEditor } from './editors/testing';
import { words } from '../testing';

describe('FieldEditor', () => {
  const loads = vi.fn<() => Promise<Type<unknown>>>();

  beforeEach(() => {
    loads.mockReset();
    loads.mockImplementation(() => Promise.resolve(UnknownEditor));
    const types: FieldTypes = { ...FIELD_TYPES, text: { ...FIELD_TYPES['text']!, editor: loads } };
    TestBed.configureTestingModule({
      providers: [
        { provide: FIELD_TYPE_REGISTRY, useValue: types },
        { provide: EditContext, useClass: TestEditContext },
      ],
    });
  });

  it('loads the type’s editor when it is first shown and binds the field to it', async () => {
    const { element } = await renderEditor('text', 'Nightly', { label: 'Schedule' });

    expect(loads).toHaveBeenCalledTimes(1);
    expect(words(element.querySelector('.flabel'))).toBe('Schedule');
    expect(element.querySelector('pre')?.textContent).toBe('"Nightly"');
  });

  it('keeps the editor and follows the value as it changes', async () => {
    const rendered = await renderEditor('text', 'Nightly', { label: 'Schedule' });
    rendered.model.set({ values: { f: 'Hourly' } });
    await rendered.settle();

    expect(loads).toHaveBeenCalledTimes(1);
    expect(rendered.element.querySelector('pre')?.textContent).toBe('"Hourly"');
  });

  it('shows a value of a type it doesn’t know read-only, as it is stored', async () => {
    const { element } = await renderEditor('hologram', { beams: 3 }, { label: 'Projector' });

    expect(words(element)).toContain('Projector');
    expect(element.querySelector('pre')?.textContent).toBe('{\n  "beams": 3\n}');
    expect(words(element.querySelector('.help'))).toBe('This version of VITALS can’t edit a “hologram” value, so it is kept as it is stored.');
    expect(element.querySelector('input, textarea, select')).toBeNull();
  });

  it('names a read-only value inside a list or table by its accessible name', async () => {
    const { element } = await renderEditor('hologram', 1, { ariaLabel: 'Projector, row 2' });

    expect(element.querySelector('.flabel')).toBeNull();
    expect(words(element.querySelector('.sr-only'))).toBe('Projector, row 2');
  });
});
