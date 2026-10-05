import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { SignIn } from './sign-in';

describe('SignIn', () => {
  const signIn = vi.fn();

  beforeEach(async () => {
    signIn.mockReset();
    await TestBed.configureTestingModule({
      imports: [SignIn],
      providers: [provideRouter([]), { provide: AuthService, useValue: { signIn } }],
    }).compileComponents();
  });

  async function open(returnUrl?: string): Promise<ComponentFixture<SignIn>> {
    const fixture = TestBed.createComponent(SignIn);
    if (returnUrl) {
      fixture.componentRef.setInput('returnUrl', returnUrl);
    }

    await fixture.whenStable();
    return fixture;
  }

  /** Types into the form and submits it, then waits for the page to settle. */
  async function attempt(fixture: ComponentFixture<SignIn>, userName: string, password: string): Promise<HTMLElement> {
    const page = fixture.nativeElement as HTMLElement;
    for (const [id, value] of [['userName', userName], ['password', password]] as const) {
      const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    return page;
  }

  async function submit(userName: string, password: string, returnUrl?: string): Promise<HTMLElement> {
    return attempt(await open(returnUrl), userName, password);
  }

  it('signs in and returns to where the user was going', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await submit(' mlee ', 'Correct-Horse-9', '/systems');

    expect(signIn).toHaveBeenCalledWith('mlee', 'Correct-Horse-9');
    expect(navigate).toHaveBeenCalledWith('/systems');
  });

  it('shows why sign-in was refused', async () => {
    signIn.mockRejectedValue(new Error('The user name or password is incorrect.'));

    const page = await submit('mlee', 'wrong');

    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('The user name or password is incorrect.');
  });

  it('asks for both fields before calling the API', async () => {
    const page = await submit('mlee', '');

    expect(signIn).not.toHaveBeenCalled();
    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('Enter your user name and password.');
  });

  it('marks both fields invalid and ties them to the error', async () => {
    signIn.mockRejectedValue(new Error('The user name or password is incorrect.'));

    const page = await submit('mlee', 'wrong');

    const alert = page.querySelector('[role=alert]')!;
    expect(alert.id).not.toBe('');
    for (const id of ['userName', 'password']) {
      const input = page.querySelector(`#${id}`)!;
      expect(input.getAttribute('aria-invalid')).toBe('true');
      expect(input.getAttribute('aria-describedby')).toBe(alert.id);
    }
  });

  it('marks nothing invalid before anything has gone wrong', async () => {
    const page = (await open()).nativeElement as HTMLElement;

    for (const id of ['userName', 'password']) {
      expect(page.querySelector(`#${id}`)!.hasAttribute('aria-invalid')).toBe(false);
      expect(page.querySelector(`#${id}`)!.hasAttribute('aria-describedby')).toBe(false);
    }
  });

  it('moves focus to the password field after a refused sign-in', async () => {
    signIn.mockRejectedValue(new Error('The user name or password is incorrect.'));

    const page = await submit('mlee', 'wrong');

    expect(document.activeElement).toBe(page.querySelector('#password'));
  });

  it('moves focus to the first empty field when a field is missing', async () => {
    const page = await submit('', 'secret');

    expect(document.activeElement).toBe(page.querySelector('#userName'));
  });

  it('announces the same error again on every refusal', async () => {
    signIn.mockRejectedValue(new Error('The user name or password is incorrect.'));
    const fixture = await open();

    const first = (await attempt(fixture, 'mlee', 'wrong')).querySelector('[role=alert]');
    const second = (await attempt(fixture, 'mlee', 'wrong')).querySelector('[role=alert]');

    expect(first).not.toBeNull();
    expect(second?.textContent?.trim()).toBe('The user name or password is incorrect.');
    // A new element, because a screen reader only speaks a live region that appears or changes.
    expect(second).not.toBe(first);
  });

  it.each(['https://example.org/phish', '//example.org', 'javascript:alert(1)', '/\t/evil.com', '/%5Cevil.com'])(
    'lands on the start page, not on %j',
    async (returnUrl) => {
      signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

      await submit('mlee', 'Correct-Horse-9', returnUrl);

      expect(navigate).toHaveBeenCalledWith('/');
    },
  );

  it('ignores a second submit while the first is still waiting for the API', async () => {
    let finish!: (user: object) => void;
    signIn.mockReturnValue(new Promise<object>((resolve) => (finish = resolve)));
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = await open();
    const page = fixture.nativeElement as HTMLElement;

    await attempt(fixture, 'mlee', 'Correct-Horse-9');
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(page.querySelector<HTMLButtonElement>('button[type=submit]')!.disabled).toBe(true);
    finish({ displayName: 'Marcus Lee' });
    await fixture.whenStable();

    expect(signIn).toHaveBeenCalledTimes(1);
  });

  it('shows a plain message when the sign-in failed without a reason', async () => {
    signIn.mockRejectedValue('not an Error');

    const page = await submit('mlee', 'Correct-Horse-9');

    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('Sign-in failed. Try again.');
  });
});
