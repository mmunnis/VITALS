import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Pager } from './pager';

@Component({
  imports: [Pager],
  template: `<app-pager [page]="page()" [pageSize]="size()" [total]="total()" (pageChange)="page.set($event)" (pageSizeChange)="size.set($event)" />`,
})
class Host {
  readonly page = signal(1);
  readonly size = signal(10);
  readonly total = signal(11);
}

@Component({
  imports: [Pager],
  template: `<app-pager label="Result pages" [sizeChoice]="false" [keepFocus]="false" [page]="page()" [pageSize]="10" [total]="30" (pageChange)="page.set($event)" />`,
})
class Bare {
  readonly page = signal(1);
}

describe('Pager', () => {
  async function render(page: number, size: number, total: number) {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.page.set(page);
    fixture.componentInstance.size.set(size);
    fixture.componentInstance.total.set(total);
    await fixture.whenStable();
    return fixture;
  }

  function texts(element: HTMLElement, selector: string): string[] {
    return [...element.querySelectorAll(selector)].map((e) => e.textContent?.trim() ?? '');
  }

  it('shows where the page is and a button per page, the current one marked', async () => {
    const page = (await render(1, 10, 11)).nativeElement as HTMLElement;

    expect(page.querySelector('.pager__pos')?.textContent).toBe('1–10 of 11');
    expect(texts(page, '.pager button[aria-label^="Page"]')).toEqual(['1', '2']);
    expect(page.querySelector('[aria-current="page"]')?.textContent?.trim()).toBe('1');
    expect(page.querySelector<HTMLButtonElement>('[aria-label="Previous page"]')?.disabled).toBe(true);
    expect(page.querySelector('nav')?.getAttribute('aria-label')).toBe('Pages');
  });

  it('can leave out rows per page, and leave the focus to the screen', async () => {
    const fixture = TestBed.createComponent(Bare);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const next = page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!;
    next.focus();

    next.click();
    await fixture.whenStable();

    expect(page.querySelector('select, .reg__foot')).toBeNull();
    expect(page.querySelector('nav')?.getAttribute('aria-label')).toBe('Result pages');
    expect(fixture.componentInstance.page()).toBe(2);
    expect(page.querySelector('.pager__pos')?.textContent).toBe('11–20 of 30');
    expect(document.activeElement).not.toBe(page.querySelector('[aria-current="page"]'));
  });

  it('moves to the page chosen and keeps focus on it', async () => {
    const fixture = await render(1, 10, 11);
    const page = fixture.nativeElement as HTMLElement;

    page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.click();
    await fixture.whenStable();

    expect(fixture.componentInstance.page()).toBe(2);
    expect(page.querySelector('.pager__pos')?.textContent).toBe('11–11 of 11');
    expect(document.activeElement?.textContent?.trim()).toBe('2');
  });

  it('keeps focus on Next while it can still be used, and moves it to the page when Next is disabled', async () => {
    const fixture = await render(1, 10, 25);
    const page = fixture.nativeElement as HTMLElement;
    const next = () => page.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!;

    next().focus();
    next().click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(next());
    expect(fixture.componentInstance.page()).toBe(2);

    next().click();
    await fixture.whenStable();
    expect(next().disabled).toBe(true);
    expect(document.activeElement?.getAttribute('aria-current')).toBe('page');
    expect(document.activeElement?.textContent?.trim()).toBe('3');
  });

  it('keeps focus on Previous while it can still be used, and moves it to the page when Previous is disabled', async () => {
    const fixture = await render(3, 10, 25);
    const page = fixture.nativeElement as HTMLElement;
    const previous = () => page.querySelector<HTMLButtonElement>('[aria-label="Previous page"]')!;

    previous().focus();
    previous().click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(previous());

    previous().click();
    await fixture.whenStable();
    expect(previous().disabled).toBe(true);
    expect(document.activeElement?.textContent?.trim()).toBe('1');
  });

  it('shortens long runs of pages around the current one', async () => {
    const page = (await render(6, 10, 200)).nativeElement as HTMLElement;

    expect(texts(page, '.pager button[aria-label^="Page"], .pager__gap')).toEqual(['1', '…', '5', '6', '7', '…', '20']);
  });

  it('offers the usual rows per page, and the remembered size when it is another', async () => {
    const fixture = await render(1, 30, 11);
    const select = (fixture.nativeElement as HTMLElement).querySelector('select')!;

    expect(texts(fixture.nativeElement, 'option')).toEqual(['10', '25', '30', '50', '100']);
    expect(select.value).toBe('30');
    select.value = '50';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(fixture.componentInstance.size()).toBe(50);
  });

  it('shows no page buttons for a single page', async () => {
    const page = (await render(1, 25, 3)).nativeElement as HTMLElement;

    expect(page.querySelector('.pager__pos')?.textContent).toBe('1–3 of 3');
    expect(page.querySelectorAll('.pager button')).toHaveLength(0);
  });
});
