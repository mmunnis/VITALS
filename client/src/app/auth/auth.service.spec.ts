import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';
import { AuthService, problemTitle } from './auth.service';

const marcus = { id: '0199b1a0-0000-7000-8000-000000000001', userName: 'mlee', displayName: 'Marcus Lee', email: null, roles: ['Reader', 'Editor'] };

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Waits for the service to send the request (it awaits between requests), then answers it. */
  async function answer(method: string, url: string, body: object | string | null, status = 200): Promise<void> {
    const request = await vi.waitFor(() => http.expectOne({ method, url }), { interval: 1 });
    if (status >= 400) {
      request.flush(body, { status, statusText: 'Error' });
    } else {
      request.flush(body);
    }
  }

  /** Makes a request fail as it does when the API can't be reached. */
  async function failToConnect(method: string, url: string): Promise<void> {
    const request = await vi.waitFor(() => http.expectOne({ method, url }), { interval: 1 });
    request.error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
  }

  async function signedInAs(): Promise<void> {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', marcus);
    await started;
  }

  it('fetches a token, then the signed-in user, at startup', async () => {
    await signedInAs();

    expect(auth.user()?.displayName).toBe('Marcus Lee');
    expect(auth.isSignedIn()).toBe(true);
  });

  it('starts signed out when the API answers 401', async () => {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', { title: 'Unauthorized' }, 401);
    await started;

    expect(auth.user()).toBeNull();
  });

  it('starts signed out, without asking who is signed in, when the token can’t be fetched', async () => {
    const started = auth.initialize();
    await failToConnect('GET', '/api/v1/auth/antiforgery');
    await started;

    expect(auth.user()).toBeNull();
    expect(auth.isSignedIn()).toBe(false);
    http.expectNone('/api/v1/me');
  });

  it('signs in between two token fetches', async () => {
    const signedIn = auth.signIn('mlee', 'Correct-Horse-9');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    const login = await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/v1/auth/login' }), { interval: 1 });
    expect(login.request.body).toEqual({ userName: 'mlee', password: 'Correct-Horse-9' });
    login.flush(marcus);
    await answer('GET', '/api/v1/auth/antiforgery', null);

    expect(await signedIn).toEqual(marcus);
    expect(auth.user()).toEqual(marcus);
  });

  it('is signed in even when the second token fetch fails', async () => {
    const signedIn = auth.signIn('mlee', 'Correct-Horse-9');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('POST', '/api/v1/auth/login', marcus);
    await failToConnect('GET', '/api/v1/auth/antiforgery');

    expect(await signedIn).toEqual(marcus);
    expect(auth.user()).toEqual(marcus);
  });

  it('reports the API’s reason when sign-in is refused', async () => {
    const signedIn = auth.signIn('mlee', 'wrong');
    const refused = expect(signedIn).rejects.toThrow('The user name or password is incorrect.');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('POST', '/api/v1/auth/login', { title: 'The user name or password is incorrect.', status: 401 }, 401);

    await refused;
    expect(auth.user()).toBeNull();
  });

  it('gives a message about the connection when the API can’t be reached', async () => {
    const signedIn = auth.signIn('mlee', 'Correct-Horse-9');
    const refused = expect(signedIn).rejects.toThrow('Sign-in failed. Check your connection and try again.');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await failToConnect('POST', '/api/v1/auth/login');

    await refused;
    expect(auth.user()).toBeNull();
  });

  it('gives the same message when the API answers without a reason', async () => {
    const signedIn = auth.signIn('mlee', 'Correct-Horse-9');
    const refused = expect(signedIn).rejects.toThrow('Sign-in failed. Check your connection and try again.');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('POST', '/api/v1/auth/login', '<html>Bad gateway</html>', 502);

    await refused;
  });

  it('signs out, then fetches a token for the signed-out visitor', async () => {
    await signedInAs();

    const signedOut = auth.signOut();
    await answer('POST', '/api/v1/auth/logout', null, 204);
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await signedOut;

    expect(auth.user()).toBeNull();
  });

  it('ends the local session even when signing out fails', async () => {
    await signedInAs();

    const signedOut = auth.signOut();
    await failToConnect('POST', '/api/v1/auth/logout');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await signedOut;

    expect(auth.user()).toBeNull();
    expect(auth.isSignedIn()).toBe(false);
  });

  it('ends the local session even when nothing more can be fetched after signing out', async () => {
    await signedInAs();

    const signedOut = auth.signOut();
    await answer('POST', '/api/v1/auth/logout', null, 204);
    await failToConnect('GET', '/api/v1/auth/antiforgery');
    await signedOut;

    expect(auth.user()).toBeNull();
  });

  it('forgets the user without asking the API when a request finds the session has ended', async () => {
    await signedInAs();

    auth.signedOut();

    expect(auth.user()).toBeNull();
    http.expectNone(() => true);
  });

  it('asks how people sign in, and offers passwords when the API can’t say', async () => {
    const options = { mode: 'hybrid', microsoft: true, tenantName: 'Riverton County', microsoftAccount: null };

    const asked = auth.signInOptions();
    await answer('GET', '/api/v1/auth/sign-in-options', options);
    const unanswered = auth.signInOptions();
    await failToConnect('GET', '/api/v1/auth/sign-in-options');

    expect(await asked).toEqual(options);
    expect(await unanswered).toEqual({ mode: 'local', microsoft: false, tenantName: null, microsoftAccount: null });
  });
});

describe('AuthService.startMicrosoft', () => {
  it('sends the browser to the API’s Microsoft sign-in, saying where to come back', () => {
    const assign = vi.fn();
    TestBed.configureTestingModule({ providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting(), { provide: DOCUMENT, useValue: { location: { assign } } }] });
    const auth = TestBed.inject(AuthService);

    auth.startMicrosoft('/systems?page=2');
    auth.startMicrosoft('/', true);

    expect(assign.mock.calls).toEqual([['/api/v1/auth/microsoft?returnUrl=%2Fsystems%3Fpage%3D2'], ['/api/v1/auth/microsoft?returnUrl=%2F&prompt=select_account']]);
  });
});

describe('problemTitle', () => {
  it('reads the title of a problem response', () => {
    expect(problemTitle(new HttpErrorResponse({ status: 401, error: { title: 'Nope' } }))).toBe('Nope');
  });

  it('has nothing for other errors', () => {
    expect(problemTitle(new HttpErrorResponse({ status: 502, error: '<html></html>' }))).toBeNull();
    expect(problemTitle(new HttpErrorResponse({ status: 400, error: { title: '' } }))).toBeNull();
    expect(problemTitle(new Error('x'))).toBeNull();
  });
});
