import { TestBed } from '@angular/core/testing';
import { CLOCK } from './dates';
import { ExpiryTag } from './expiry-tag';

describe('ExpiryTag', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [{ provide: CLOCK, useValue: () => new Date('2026-10-03T12:00:00Z') }] }));

  async function tag(expiresOn: string): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(ExpiryTag);
    fixture.componentRef.setInput('expiresOn', expiresOn);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it.each([
    ['2026-10-31', 'Warning28d', 'dtag dtag--warn', ', expires in 28 days'],
    ['2026-10-09', 'Critical6d', 'dtag dtag--crit', ', expires in 6 days'],
    ['2026-09-30', 'Expired3d', 'dtag dtag--crit', ', expired 3 days ago'],
    ['2026-12-01', 'Upcoming59d', 'dtag', ', expires in 59 days'],
    ['2027-02-14', 'OK134d', 'dtag', ', expires in 134 days'],
  ])('shows %s by how close it is', async (expiresOn, text, classes, spoken) => {
    const page = await tag(expiresOn);

    expect(page.querySelector('.dtag')?.textContent?.replace(/\s/g, '')).toBe(text);
    expect(page.querySelector('.dtag')?.className).toBe(classes);
    expect(page.querySelector('.sr-only')?.textContent).toBe(spoken);
  });
});
