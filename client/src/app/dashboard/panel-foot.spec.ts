import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { words } from '../testing';
import { ITEMS } from './dashboard-view';
import { PanelFoot } from './panel-foot';

@Component({
  imports: [PanelFoot],
  template: `<app-panel-foot [total]="total()" [page]="page()" [pageSize]="size()" [noun]="noun" (pageChange)="page.set($event)" (pageSizeChange)="size.set($event)" />`,
})
class Host {
  readonly total = signal(8);
  readonly page = signal(1);
  readonly size = signal(5);
  readonly noun = ITEMS;
}

describe('PanelFoot', () => {
  async function render(total = 8) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.total.set(total);
    await fixture.whenStable();
    return { fixture, foot: fixture.nativeElement as HTMLElement };
  }

  it('says which rows are shown, and pages when there is more than one', async () => {
    const { foot } = await render();

    expect(words(foot.querySelector('.pfoot__pos'))).toBe('1–5 of 8 items');
    expect(foot.querySelector('.pager')?.getAttribute('aria-label')).toBe('Pages of items');
    expect([...foot.querySelectorAll('.pager button')].map((b) => b.getAttribute('aria-label'))).toEqual(['Previous page', 'Page 1', 'Page 2', 'Next page']);
    expect(foot.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('1');
    expect(foot.querySelector('select')?.getAttribute('aria-label')).toBe('Items per page');
    expect([...foot.querySelectorAll('option')].map((o) => o.textContent?.trim())).toEqual(['5', '10', '25', '50']);
  });

  it('has no pages for one page of rows', async () => {
    const { foot } = await render(3);

    expect(words(foot.querySelector('.pfoot__pos'))).toBe('3 items');
    expect(foot.querySelector('.pager')).toBeNull();
  });

  it('moves to a page, keeping the focus on Next while it can still be used, and changes the page size', async () => {
    const { fixture, foot } = await render(12);

    foot.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.page()).toBe(2);
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Next page');

    foot.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.page()).toBe(3);
    expect(document.activeElement?.getAttribute('aria-label')).toBe('Page 3');

    const select = foot.querySelector('select')!;
    select.value = '25';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(fixture.componentInstance.size()).toBe(25);
  });
});
