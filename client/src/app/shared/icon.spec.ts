import { TestBed } from '@angular/core/testing';
import { Icon } from './icon';

describe('Icon', () => {
  it('draws the named icon as decoration, at the size asked for', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'copy');
    fixture.componentRef.setInput('size', 'xs');
    await fixture.whenStable();
    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg')!;

    expect(svg.getAttribute('class')).toBe('ico ico--xs');
    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.namespaceURI).toBe('http://www.w3.org/2000/svg');
    expect(svg.querySelector('rect')?.namespaceURI).toBe('http://www.w3.org/2000/svg');
    expect(svg.querySelectorAll('rect, path')).toHaveLength(2);
  });

  it('is 16 pixels unless told otherwise', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'search');
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('svg')!.getAttribute('class')).toBe('ico');
  });
});
