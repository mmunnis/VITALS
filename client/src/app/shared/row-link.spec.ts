import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { MockInstance } from 'vitest';
import { RowLink } from './row-link';

@Component({
  imports: [RowLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <table>
      <tbody>
        <tr appRowLink>
          <td class="pick"><label><input type="checkbox" aria-label="Select Harbor HR" /></label></td>
          <th scope="row"><a href="/systems/harbor" data-row-link>Harbor HR</a></th>
          <td class="owner">Dana Whitfield</td>
          <td><button type="button">Acknowledge</button></td>
        </tr>
      </tbody>
    </table>
  `,
})
class Host {}

describe('RowLink', () => {
  let root: HTMLElement;
  const followed = vi.fn();
  let opened: MockInstance<typeof window.open>;

  beforeEach(async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    root = fixture.nativeElement as HTMLElement;
    followed.mockClear();
    // Stands in for routerLink, which handles a plain click on the link in the app.
    root.querySelector('a')!.addEventListener('click', (event) => {
      event.preventDefault();
      followed();
    });
    opened = vi.spyOn(window, 'open').mockReturnValue(null);
  });

  afterEach(() => {
    opened.mockRestore();
    window.getSelection()?.removeAllRanges();
  });

  function clickOn(selector: string, init: MouseEventInit = {}): void {
    root.querySelector(selector)!.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, button: 0, ...init }));
  }

  it('follows the row link when anywhere else in the row is clicked', () => {
    clickOn('.owner');

    expect(followed).toHaveBeenCalledTimes(1);
    expect(opened).not.toHaveBeenCalled();
  });

  it('leaves the link, buttons, check boxes and their labels to themselves', () => {
    clickOn('a');
    clickOn('button');
    clickOn('input');
    clickOn('label');

    expect(followed).toHaveBeenCalledTimes(1); // the link's own click, not a second one from the row
    expect(opened).not.toHaveBeenCalled();
  });

  it('opens the link in a new tab on Command-, Control- or Shift-click', () => {
    clickOn('.owner', { metaKey: true });
    clickOn('.owner', { ctrlKey: true });
    clickOn('.owner', { shiftKey: true });

    expect(opened).toHaveBeenCalledTimes(3);
    expect(opened).toHaveBeenCalledWith(expect.stringMatching(/\/systems\/harbor$/), '_blank', 'noopener');
    expect(followed).not.toHaveBeenCalled();
  });

  it('does nothing for another button, or while text in the row is selected', () => {
    clickOn('.owner', { button: 1 });

    const range = document.createRange();
    range.selectNodeContents(root.querySelector('.owner')!);
    window.getSelection()!.addRange(range);
    clickOn('.owner');

    expect(followed).not.toHaveBeenCalled();
    expect(opened).not.toHaveBeenCalled();
  });
});
