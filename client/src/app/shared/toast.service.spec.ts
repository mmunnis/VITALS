import { TestBed } from '@angular/core/testing';
import { TOAST_FADE_MS, TOAST_MS, ToastService } from './toast.service';
import { Toasts } from './toasts';

describe('ToastService and the toast region', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('shows a toast in the polite status region, then fades it out and removes it', () => {
    const fixture = TestBed.createComponent(Toasts);
    const region = (fixture.nativeElement as HTMLElement).querySelector('.toasts')!;
    expect(region.getAttribute('role')).toBe('status');
    expect(region.getAttribute('aria-live')).toBe('polite');

    TestBed.inject(ToastService).show('Copied svc_harbor_sftp.');
    fixture.detectChanges();
    expect(region.querySelector('.toast')?.textContent).toBe('Copied svc_harbor_sftp.');

    vi.advanceTimersByTime(TOAST_MS);
    fixture.detectChanges();
    expect(region.querySelector('.toast')?.classList.contains('is-leaving')).toBe(true);

    vi.advanceTimersByTime(TOAST_FADE_MS);
    fixture.detectChanges();
    expect(region.querySelector('.toast')).toBeNull();
  });
});
