import { TestBed } from '@angular/core/testing';
import type { FieldShape } from './field-type';
import { FieldValue } from './field-value';

/** Renders a value the way the record page does, for the field-type tests. */
export async function renderValue(type: string, value: unknown, settings: Record<string, unknown> | null = null, label = 'Field'): Promise<HTMLElement> {
  const field: FieldShape = { key: 'field', label, type, settings };
  const fixture = TestBed.createComponent(FieldValue);
  fixture.componentRef.setInput('field', field);
  fixture.componentRef.setInput('value', value);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

/** The visible text, with runs of white space made single. */
export function shownText(element: HTMLElement): string {
  return (element.textContent ?? '').replace(/\s+/g, ' ').trim();
}
