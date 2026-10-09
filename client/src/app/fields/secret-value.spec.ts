import { HttpErrorResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { ToastService } from '../shared/toast.service';
import { words } from '../testing';
import { RecordContext } from './record-context';
import { REVEAL_SECONDS, SecretValue } from './secret-value';
import { SecretsService } from './secrets.service';

const editor: MeResponse = { id: 'u-1', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] };
const reader: MeResponse = { id: 'u-2', userName: 'pr', displayName: 'Priya Raman', email: null, roles: ['Reader'] };

describe('SecretValue', () => {
  const user = signal<MeResponse | null>(editor);
  const reveal = vi.fn();
  const show = vi.fn();
  const writeText = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers();
    user.set(editor);
    reveal.mockReset().mockResolvedValue('not-a-real-password (VITALS sample data)');
    show.mockClear();
    writeText.mockReset().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: AuthService, useValue: { user } },
        { provide: SecretsService, useValue: { reveal } },
        { provide: ToastService, useValue: { show } },
        { provide: RecordContext, useValue: { recordId: signal('feed-1'), attachments: signal([]) } },
      ],
    });
  });

  afterEach(() => vi.useRealTimers());

  function render(hasStoredValue = true): ComponentFixture<SecretValue> {
    const fixture = TestBed.createComponent(SecretValue);
    fixture.componentRef.setInput('fieldKey', 'secrets');
    fixture.componentRef.setInput('valueId', 'a1');
    fixture.componentRef.setInput('name', 'svc_harbor_sftp');
    fixture.componentRef.setInput('hasStoredValue', hasStoredValue);
    fixture.detectChanges();
    return fixture;
  }

  const page = (fixture: ComponentFixture<SecretValue>) => fixture.nativeElement as HTMLElement;

  /** Presses Reveal and lets the API's answer arrive. */
  async function revealIn(fixture: ComponentFixture<SecretValue>): Promise<void> {
    page(fixture).querySelector<HTMLButtonElement>('.reveal')!.click();
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();
  }

  it('tells readers a value is stored, without a way to reveal it', () => {
    user.set(reader);
    const fixture = render();

    expect(words(page(fixture))).toBe('Value stored Editors and administrators can reveal it.');
    expect(page(fixture).querySelector('button')).toBeNull();
  });

  it('says when no value is stored', () => {
    expect(words(page(render(false)))).toBe('No value stored in VITALS.');
  });

  it('reveals the value for an editor, with copy, hide and a 30-second countdown', async () => {
    const fixture = render();
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('••••••••••••••••');
    expect(words(page(fixture).querySelector('.reveal'))).toBe('Reveal value of svc_harbor_sftp');

    await revealIn(fixture);

    expect(reveal).toHaveBeenCalledWith('feed-1', 'secrets', 'a1');
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('not-a-real-password (VITALS sample data)');
    expect(page(fixture).querySelector('.secret')?.classList.contains('is-open')).toBe(true);
    expect(page(fixture).querySelector('.timer__txt')?.textContent).toBe(`Hides in ${REVEAL_SECONDS} s`);
    expect(page(fixture).querySelectorAll('.ticks i:not(.off)')).toHaveLength(REVEAL_SECONDS);
    expect(page(fixture).querySelector('.logged span')?.textContent).toMatch(/^This reveal was logged for Marcus Lee at \d{1,2}:\d{2} [AP]M\.$/);
    expect(page(fixture).querySelector('[aria-live]')?.textContent).toBe('Value shown. It hides in 30 seconds.');
    expect(page(fixture).querySelector('.reveal')).toBeNull();
  });

  it('hides the value after 30 seconds, and says so', async () => {
    const fixture = render();
    await revealIn(fixture);

    vi.advanceTimersByTime((REVEAL_SECONDS - 1) * 1000);
    fixture.detectChanges();
    expect(page(fixture).querySelector('.timer__txt')?.textContent).toBe('Hides in 1 s');
    expect(page(fixture).querySelectorAll('.ticks i:not(.off)')).toHaveLength(1);

    vi.advanceTimersByTime(1000);
    fixture.detectChanges();
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('••••••••••••••••');
    expect(page(fixture).textContent).not.toContain('not-a-real-password');
    expect(page(fixture).querySelector('[aria-live]')?.textContent).toBe('Value hidden.');
    expect(page(fixture).querySelector('.timer')).toBeNull();
  });

  it('hides the value at once on Hide now', async () => {
    const fixture = render();
    await revealIn(fixture);

    page(fixture).querySelector<HTMLButtonElement>('.hide')!.click();
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('copies the value and says so, without putting it in the toast', async () => {
    const fixture = render();
    await revealIn(fixture);

    page(fixture).querySelector<HTMLButtonElement>('.copy-value')!.click();
    await vi.advanceTimersByTimeAsync(0);

    expect(writeText).toHaveBeenCalledWith('not-a-real-password (VITALS sample data)');
    expect(show).toHaveBeenCalledWith('Value copied. Paste it where you need it.');
  });

  it('forgets the value when the page navigates', async () => {
    const fixture = render();
    await revealIn(fixture);

    void TestBed.inject(Router).navigateByUrl('/components/other');
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('forgets the value when the user signs out', async () => {
    const fixture = render();
    await revealIn(fixture);

    user.set(null);
    TestBed.tick();
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('forgets the value when the browser leaves the page, and when the component goes away', async () => {
    const fixture = render();
    await revealIn(fixture);

    window.dispatchEvent(new Event('pagehide'));
    fixture.detectChanges();
    expect(page(fixture).textContent).not.toContain('not-a-real-password');

    await revealIn(fixture);
    const hide = vi.spyOn(fixture.componentInstance, 'hide');
    fixture.destroy();
    expect(hide).toHaveBeenCalledWith(false);
  });

  it('drops a value that arrives after the page moved on', async () => {
    let answer!: (value: string) => void;
    reveal.mockReturnValue(new Promise<string>((resolve) => (answer = resolve)));
    const fixture = render();
    page(fixture).querySelector<HTMLButtonElement>('.reveal')!.click();

    void TestBed.inject(Router).navigateByUrl('/components/other');
    await vi.advanceTimersByTimeAsync(0);
    answer('not-a-real-password (VITALS sample data)');
    await vi.advanceTimersByTimeAsync(0);
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
    expect(page(fixture).querySelector('.timer')).toBeNull();
  });

  it('hides the value when the browser hides the page', async () => {
    const fixture = render();
    await revealIn(fixture);

    Object.defineProperty(document, 'hidden', { value: true, configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
    fixture.detectChanges();
    Object.defineProperty(document, 'hidden', { value: false, configurable: true });

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('starts hidden again when a different secret takes this place', async () => {
    const fixture = render();
    await revealIn(fixture);

    fixture.componentRef.setInput('valueId', 'a2');
    TestBed.tick();
    fixture.detectChanges();

    expect(page(fixture).textContent).not.toContain('not-a-real-password');
  });

  it('counts down by the clock, so a pause in the timers doesn’t stretch it', async () => {
    const fixture = render();
    await revealIn(fixture);

    vi.setSystemTime(Date.now() + 25_000);
    vi.advanceTimersByTime(1000);
    fixture.detectChanges();

    expect(page(fixture).querySelector('.timer__txt')?.textContent).toBe('Hides in 4 s');
  });

  it('says why a reveal was refused, and shows nothing', async () => {
    reveal.mockRejectedValue(new HttpErrorResponse({ status: 403 }));
    const fixture = render();

    await revealIn(fixture);

    expect(page(fixture).querySelector('[role="alert"]')?.textContent).toBe('Your role can’t reveal secret values. Ask a VITALS administrator if you need to.');
    expect(page(fixture).querySelector('.secret__val')?.textContent).toBe('••••••••••••••••');
  });
});
