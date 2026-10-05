import { TestBed } from '@angular/core/testing';
import { CopyButton } from './copy-button';
import { ToastService } from './toast.service';

describe('CopyButton', () => {
  const show = vi.fn();
  const writeText = vi.fn();

  beforeEach(() => {
    show.mockClear();
    writeText.mockReset();
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    TestBed.configureTestingModule({ providers: [{ provide: ToastService, useValue: { show } }] });
  });

  async function press(value: string, label?: string): Promise<HTMLButtonElement> {
    const fixture = TestBed.createComponent(CopyButton);
    fixture.componentRef.setInput('value', value);
    if (label) {
      fixture.componentRef.setInput('label', label);
    }

    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button')!;
    button.click();
    await fixture.whenStable();
    return button;
  }

  it('copies the value and confirms it', async () => {
    writeText.mockResolvedValue(undefined);

    const button = await press('hrapp-p01.corp.riverton.example');

    expect(button.getAttribute('aria-label')).toBe('Copy hrapp-p01.corp.riverton.example');
    expect(writeText).toHaveBeenCalledWith('hrapp-p01.corp.riverton.example');
    expect(show).toHaveBeenCalledWith('Copied hrapp-p01.corp.riverton.example.');
  });

  it('names what it copies when told', async () => {
    writeText.mockResolvedValue(undefined);

    const button = await press('https://harbor.riverton.example', 'production URL');

    expect(button.getAttribute('aria-label')).toBe('Copy production URL');
    expect(show).toHaveBeenCalledWith('Copied production URL.');
  });

  it('says so when the browser refuses', async () => {
    writeText.mockRejectedValue(new Error('denied'));

    await press('10.20.4.11');

    expect(show).toHaveBeenCalledWith('Couldn’t copy. Select the text and copy it instead.');
  });
});
