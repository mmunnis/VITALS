import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { DEVELOPMENT_BUILD, appVersion } from '../app-info';
import { routes } from '../app.routes';
import { AuthService } from '../auth/auth.service';
import { OrganizationService } from '../shared/organization.service';
import { SignIn } from './sign-in';

describe('SignIn', () => {
  const signIn = vi.fn();
  const incorrect = 'The user name or password is incorrect.';
  const organization = signal<string | null>(null);

  async function configure(development = true): Promise<void> {
    signIn.mockReset();
    await TestBed.configureTestingModule({
      imports: [SignIn],
      providers: [
        provideRouter(routes),
        { provide: AuthService, useValue: { signIn } },
        { provide: DEVELOPMENT_BUILD, useValue: development },
        { provide: OrganizationService, useValue: { name: organization } },
      ],
    }).compileComponents();
  }

  beforeEach(() => configure());

  async function open(inputs: { returnUrl?: unknown; reason?: unknown } = {}): Promise<ComponentFixture<SignIn>> {
    const fixture = TestBed.createComponent(SignIn);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }

    await fixture.whenStable();
    return fixture;
  }

  function type(page: HTMLElement, id: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  /** Types into the form and submits it, then waits for the page to settle. */
  async function attempt(fixture: ComponentFixture<SignIn>, userName: string, password: string): Promise<HTMLElement> {
    const page = fixture.nativeElement as HTMLElement;
    type(page, 'userName', userName);
    type(page, 'password', password);
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    return page;
  }

  async function submit(userName: string, password: string, returnUrl?: unknown): Promise<HTMLElement> {
    return attempt(await open({ returnUrl }), userName, password);
  }

  /** The text as read: the second line of a message (.note__sub) is a block of its own. */
  function text(element: Element | null | undefined): string {
    if (!element) {
      return '';
    }

    const copy = element.cloneNode(true) as Element;
    copy.querySelectorAll('.note__sub').forEach((line) => line.before(' '));
    return (copy.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  function message(page: HTMLElement): string {
    return text(page.querySelector('.msg'));
  }

  async function press(fixture: ComponentFixture<SignIn>, type: 'keydown' | 'keyup', capsLock: boolean): Promise<void> {
    const password = (fixture.nativeElement as HTMLElement).querySelector('#password')!;
    password.dispatchEvent(new KeyboardEvent(type, { key: 'a', modifierCapsLock: capsLock }));
    await fixture.whenStable();
  }

  it('signs in and returns to where the user was going', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await submit(' mlee ', 'Correct-Horse-9', '/systems');

    expect(signIn).toHaveBeenCalledWith('mlee', 'Correct-Horse-9');
    expect(navigate).toHaveBeenCalledWith('/systems');
  });

  it('spells out VITALS in the legend, and says the name once to a screen reader', async () => {
    const page = (await open()).nativeElement as HTMLElement;
    const legend = page.querySelector('aside.legend')!;

    expect(legend.getAttribute('aria-labelledby')).toBe(legend.querySelector('h2')!.id);
    expect(text(legend.querySelector('h2'))).toBe('VITALS');
    expect([...legend.querySelectorAll('.legend__g')].map(text).join('')).toBe('VITALS');
    expect([...legend.querySelectorAll('.legend__word')].map(text)).toEqual(['Vended', 'In-house', 'Technology', 'Asset', 'Library', 'System']);
    expect([...legend.querySelectorAll('.legend__word b')].map(text)).toEqual(['V', 'I', 'T', 'A', 'L', 'S']);
    // The big letters, the column heads and the styled words are hidden; each word is read once, plainly.
    for (const hidden of legend.querySelectorAll('.legend__g, .legend__head, .legend__word')) {
      expect(hidden.getAttribute('aria-hidden')).toBe('true');
    }

    expect([...legend.querySelectorAll('li .sr-only')].map(text)).toEqual(['Vended', 'In-house', 'Technology', 'Asset', 'Library', 'System']);
  });

  it('names the server and the client’s version in the legend', async () => {
    const page = (await open()).nativeElement as HTMLElement;

    expect(appVersion).toBe('0.1.0');
    expect(text(page.querySelector('.legend__strip .mono'))).toBe([window.location.host, '0.1.0'].filter(Boolean).join(' · '));
  });

  it('says which account to use and who gives out accounts', async () => {
    const page = (await open()).nativeElement as HTMLElement;

    expect(text(page.querySelector('h1'))).toBe('Sign in');
    expect(text(page.querySelector('.head .sub'))).toBe('Use your VITALS account, not your Windows sign‑in.');
    expect(text(page.querySelector('.need'))).toBe('Need an account? Ask a VITALS administrator.');
  });

  it('names the organization above “Sign in”, or VITALS when Settings has no name', async () => {
    const plain = (await open()).nativeElement as HTMLElement;
    expect(text(plain.querySelector('.head .eyebrow'))).toBe('VITALS');

    organization.set('Riverton County IT');
    const named = (await open()).nativeElement as HTMLElement;
    organization.set(null);

    expect(text(named.querySelector('.head .eyebrow'))).toBe('Riverton County IT');
  });

  it('shows the development tape on a development build', async () => {
    const page = (await open()).nativeElement as HTMLElement;

    expect([...page.querySelectorAll('.devtape__txt > span')].map(text)).toEqual(['DEVELOPMENT', 'Test server. Nothing here is production data.']);
  });

  it('never shows the development tape on a production build', async () => {
    TestBed.resetTestingModule();
    await configure(false);

    const page = (await open()).nativeElement as HTMLElement;

    expect(page.querySelector('.devtape')).toBeNull();
  });

  it('tells the user the credentials were refused, and what to do if it keeps failing', async () => {
    signIn.mockRejectedValue(new Error(incorrect));

    const page = await submit('mlee', 'wrong');

    const alert = page.querySelector('[role=alert]')!;
    expect(text(alert.querySelector('strong'))).toBe(incorrect);
    expect(text(alert)).toBe(`${incorrect} Check both and try again. If it still fails, wait 15 minutes, then ask a VITALS administrator.`);
    expect(text(alert.querySelector('.note__sub'))).toBe('If it still fails, wait 15 minutes, then ask a VITALS administrator.');
    expect(alert.classList).toContain('note--err');
  });

  it('shows the API’s reason for any other failure, in the same style', async () => {
    signIn.mockRejectedValue(new Error('Too many requests. Wait a moment and try again.'));

    const page = await submit('mlee', 'Correct-Horse-9');

    const alert = page.querySelector('[role=alert]')!;
    expect(text(alert)).toBe('Too many requests. Wait a moment and try again.');
    expect(alert.classList).toContain('note--err');
  });

  it('asks for both fields before calling the API', async () => {
    const page = await submit('mlee', '');

    expect(signIn).not.toHaveBeenCalled();
    expect(text(page.querySelector('[role=alert]'))).toBe('Enter your user name and password.');
  });

  it('marks the password invalid after a refusal, clears it and ties it to the message', async () => {
    signIn.mockRejectedValue(new Error(incorrect));

    const page = await submit('mlee', 'wrong');

    const messageId = page.querySelector('[role=alert] p')!.id;
    const password = page.querySelector<HTMLInputElement>('#password')!;
    expect(messageId).not.toBe('');
    expect(password.getAttribute('aria-invalid')).toBe('true');
    expect(password.getAttribute('aria-describedby')).toBe(messageId);
    expect(password.value).toBe('');
    expect(page.querySelector<HTMLInputElement>('#userName')!.value).toBe('mlee');
  });

  it('marks only the empty fields invalid when something is missing', async () => {
    const page = await submit('', 'secret');

    const messageId = page.querySelector('[role=alert] p')!.id;
    expect(page.querySelector('#userName')!.getAttribute('aria-invalid')).toBe('true');
    expect(page.querySelector('#userName')!.getAttribute('aria-describedby')).toBe(messageId);
    expect(page.querySelector('#password')!.hasAttribute('aria-invalid')).toBe(false);
  });

  it('stops calling a field invalid once the user types in it', async () => {
    const fixture = await open();
    const page = await attempt(fixture, '', '');

    type(page, 'userName', 'mlee');
    await fixture.whenStable();

    expect(page.querySelector('#userName')!.hasAttribute('aria-invalid')).toBe(false);
    expect(page.querySelector('#password')!.getAttribute('aria-invalid')).toBe('true');
  });

  it('marks nothing invalid before anything has gone wrong', async () => {
    const page = (await open()).nativeElement as HTMLElement;

    for (const id of ['userName', 'password']) {
      expect(page.querySelector(`#${id}`)!.hasAttribute('aria-invalid')).toBe(false);
      expect(page.querySelector(`#${id}`)!.hasAttribute('aria-describedby')).toBe(false);
    }
  });

  it('moves focus to the password field after a refused sign-in', async () => {
    signIn.mockRejectedValue(new Error(incorrect));

    const page = await submit('mlee', 'wrong');

    expect(document.activeElement).toBe(page.querySelector('#password'));
  });

  it('moves focus to the first empty field when a field is missing', async () => {
    const page = await submit('', 'secret');

    expect(document.activeElement).toBe(page.querySelector('#userName'));
  });

  it('announces the same error again on every refusal', async () => {
    signIn.mockRejectedValue(new Error(incorrect));
    const fixture = await open();

    const first = (await attempt(fixture, 'mlee', 'wrong')).querySelector('[role=alert]');
    const second = (await attempt(fixture, 'mlee', 'wrong')).querySelector('[role=alert]');

    expect(first).not.toBeNull();
    expect(text(second?.querySelector('strong'))).toBe(incorrect);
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

  it('lands on the start page, with no error, when returnUrl is repeated', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    const page = await submit('mlee', 'Correct-Horse-9', ['/a', '/b']);

    expect(navigate).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith('/');
    expect(page.querySelector('[role=alert]')).toBeNull();
  });

  it('falls back to the start page, with no error, when the return URL cannot be opened', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockRejectedValueOnce(new Error('Cannot match any routes')).mockResolvedValue(true);

    const page = await submit('mlee', 'Correct-Horse-9', '/systems');

    expect(navigate.mock.calls.map(([url]) => url)).toEqual(['/systems', '/']);
    expect(page.querySelector('[role=alert]')).toBeNull();
    expect(page.querySelector<HTMLInputElement>('#password')!.value).toBe('');
  });

  it('never shows a navigation failure as a refused sign-in, even when the start page fails too', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockRejectedValue(new Error('Navigation failed'));

    const page = await submit('mlee', 'Correct-Horse-9', '/systems');

    expect(page.querySelector('[role=alert]')).toBeNull();
    expect(message(page)).toBe('');
    expect(page.querySelector<HTMLInputElement>('#password')!.disabled).toBe(false);
  });

  it('ignores a second submit while the first is still waiting for the API', async () => {
    let finish!: (user: object) => void;
    signIn.mockReturnValue(new Promise<object>((resolve) => (finish = resolve)));
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = await open();
    const page = fixture.nativeElement as HTMLElement;

    await attempt(fixture, 'mlee', 'Correct-Horse-9');
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    // The button keeps focus while busy (aria-disabled), and the fields wait.
    expect(page.querySelector('button[type=submit]')!.getAttribute('aria-disabled')).toBe('true');
    expect(text(page.querySelector('button[type=submit]'))).toBe('Signing in…');
    expect(text(page.querySelector('[role=status]'))).toBe('Signing in…');
    expect(page.querySelector<HTMLInputElement>('#password')!.disabled).toBe(true);
    finish({ displayName: 'Marcus Lee' });
    await fixture.whenStable();

    expect(signIn).toHaveBeenCalledTimes(1);
  });

  it('shows a plain message when the sign-in failed without a reason', async () => {
    signIn.mockRejectedValue('not an Error');

    const page = await submit('mlee', 'Correct-Horse-9');

    expect(text(page.querySelector('[role=alert]'))).toBe('Sign-in failed. Try again.');
  });

  describe('Caps Lock', () => {
    it('warns while Caps Lock is on, and stops when it is off', async () => {
      const fixture = await open();
      const page = fixture.nativeElement as HTMLElement;
      const password = page.querySelector('#password')!;

      await press(fixture, 'keydown', true);
      const caps = page.querySelector('.caps');
      expect(text(caps)).toBe('Caps Lock is on.');
      expect(password.getAttribute('aria-describedby')).toBe(caps!.id);

      await press(fixture, 'keyup', false);
      expect(page.querySelector('.caps')).toBeNull();
      expect(password.hasAttribute('aria-describedby')).toBe(false);
    });

    it('drops the warning when the password field loses focus', async () => {
      const fixture = await open();
      const page = fixture.nativeElement as HTMLElement;

      await press(fixture, 'keydown', true);
      page.querySelector('#password')!.dispatchEvent(new FocusEvent('blur'));
      await fixture.whenStable();

      expect(page.querySelector('.caps')).toBeNull();
    });

    it('is described together with a refusal', async () => {
      signIn.mockRejectedValue(new Error(incorrect));
      const fixture = await open();
      const page = await attempt(fixture, 'mlee', 'wrong');

      await press(fixture, 'keydown', true);

      const ids = page.querySelector('#password')!.getAttribute('aria-describedby')!.split(' ');
      expect(ids).toEqual([page.querySelector('.caps')!.id, page.querySelector('[role=alert] p')!.id]);
    });
  });

  describe('Show and Hide password', () => {
    it.each([false, true])('keeps the password away from spell checkers and autocorrect (shown: %j)', async (shown) => {
      const fixture = await open();
      const page = fixture.nativeElement as HTMLElement;
      const password = page.querySelector<HTMLInputElement>('#password')!;
      if (shown) {
        page.querySelector<HTMLButtonElement>('.pw__toggle')!.click();
        await fixture.whenStable();
      }

      expect(password.type).toBe(shown ? 'text' : 'password');
      expect(password.getAttribute('spellcheck')).toBe('false');
      expect(password.getAttribute('autocapitalize')).toBe('none');
      expect(password.getAttribute('autocorrect')).toBe('off');
    });

    it('shows the password as text and back, and says what the button will do', async () => {
      const fixture = await open();
      const page = fixture.nativeElement as HTMLElement;
      const password = page.querySelector<HTMLInputElement>('#password')!;
      const toggle = page.querySelector<HTMLButtonElement>('.pw__toggle')!;

      expect(password.type).toBe('password');
      expect(toggle.getAttribute('aria-label')).toBe('Show password');
      expect(toggle.getAttribute('aria-controls')).toBe('password');
      expect(text(toggle)).toBe('Show');

      toggle.click();
      await fixture.whenStable();
      expect(password.type).toBe('text');
      expect(toggle.getAttribute('aria-label')).toBe('Hide password');
      expect(text(toggle)).toBe('Hide');

      toggle.click();
      await fixture.whenStable();
      expect(password.type).toBe('password');
      expect(toggle.getAttribute('aria-label')).toBe('Show password');
    });
  });

  describe('why the user is here', () => {
    it('says the session ended and names the screen the user goes back to', async () => {
      const page = (await open({ reason: 'expired', returnUrl: '/systems?page=2' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('Your session ended. Sign in to go back to Systems. VITALS signs you out after 8 hours without activity.');
      expect(text(page.querySelector('.msg .trail'))).toBe('Systems');
      expect(page.querySelector('.msg .note--info')).not.toBeNull();
    });

    it.each([
      ['/dashboard', 'Dashboard'],
      ['/knowledge', 'Knowledge'],
      ['/search#results', 'Search'],
    ])('names %j as %j', async (returnUrl, screen) => {
      const page = (await open({ reason: 'expired', returnUrl })).nativeElement as HTMLElement;

      expect(text(page.querySelector('.msg .trail'))).toBe(screen);
    });

    it.each([undefined, '/no-such-screen', 'https://example.org/systems', '//example.org/systems'])(
      'says “where you were” when the screen of %j is not known',
      async (returnUrl) => {
        const page = (await open({ reason: 'expired', returnUrl })).nativeElement as HTMLElement;

        expect(message(page)).toBe('Your session ended. Sign in to go back to where you were. VITALS signs you out after 8 hours without activity.');
        expect(page.querySelector('.msg .trail')).toBeNull();
      },
    );

    it.each([
      ['/sign-in'],
      ['/sign-in?returnUrl=%2Fsystems'],
      ['/sign-in#top'],
    ])('does not name the sign-in page itself for %j', async (returnUrl) => {
      const page = (await open({ reason: 'expired', returnUrl })).nativeElement as HTMLElement;

      expect(message(page)).toBe('Your session ended. Sign in to go back to where you were. VITALS signs you out after 8 hours without activity.');
      expect(page.querySelector('.msg .trail')).toBeNull();
    });

    it.each([[['/systems', '/dashboard']], [['/systems']], [['/a', '/b', '/c']]])('ignores a repeated returnUrl %j, with or without a reason', async (returnUrl) => {
      const errors = vi.spyOn(console, 'error');
      const expired = (await open({ reason: 'expired', returnUrl })).nativeElement as HTMLElement;
      const plain = (await open({ returnUrl })).nativeElement as HTMLElement;

      expect(message(expired)).toBe('Your session ended. Sign in to go back to where you were. VITALS signs you out after 8 hours without activity.');
      expect(expired.querySelector('.trail')).toBeNull();
      expect(message(plain)).toBe('');
      expect(plain.querySelector('.trail')).toBeNull();
      expect(plain.querySelector('[role=alert]')).toBeNull();
      expect(errors).not.toHaveBeenCalled();
    });

    it.each([[['expired', 'signed-out']], [['expired']], [['signed-out']], [42], [{ expired: true }]])('shows nothing for a reason that is not a single string, %j', async (reason) => {
      const page = (await open({ reason, returnUrl: '/systems' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('');
    });

    it('says nothing about a session for a plain deep link', async () => {
      const page = (await open({ returnUrl: '/systems' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('');
    });

    it('confirms the user signed out', async () => {
      const page = (await open({ reason: 'signed-out' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('You’re signed out. On a shared computer, close the browser too.');
      expect(page.querySelector('.msg .note--ok')).not.toBeNull();
    });

    it.each(['other', 'EXPIRED', '<b>x</b>', ''])('ignores the unknown reason %j', async (reason) => {
      const page = (await open({ reason, returnUrl: '/systems' })).nativeElement as HTMLElement;

      expect(message(page)).toBe('');
    });

    it('replaces the session message with the outcome of the next attempt', async () => {
      signIn.mockRejectedValue(new Error(incorrect));
      const fixture = await open({ reason: 'expired', returnUrl: '/systems' });

      const page = await attempt(fixture, 'mlee', 'wrong');

      expect(page.querySelectorAll('.msg .note')).toHaveLength(1);
      expect(text(page.querySelector('.msg strong'))).toBe(incorrect);
    });
  });
});
