import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';
import { AuthService } from './auth.service';

const marcus = { id: '0199b1a0-0000-7000-8000-000000000001', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] };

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

  /** Answers the next request, after letting the service's awaits run. */
  async function answer(method: string, url: string, body: object | null, status = 200): Promise<void> {
    await Promise.resolve();
    await Promise.resolve();
    const request = http.expectOne({ method, url });
    if (status >= 400) {
      request.flush(body, { status, statusText: 'Error' });
    } else {
      request.flush(body);
    }
  }

  it('fetches a token, then the signed-in user, at startup', async () => {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', marcus);
    await started;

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

  it('signs in between two token fetches', async () => {
    const signedIn = auth.signIn('mlee', 'Correct-Horse-9');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await Promise.resolve();
    const login = http.expectOne({ method: 'POST', url: '/api/v1/auth/login' });
    expect(login.request.body).toEqual({ userName: 'mlee', password: 'Correct-Horse-9' });
    login.flush(marcus);
    await answer('GET', '/api/v1/auth/antiforgery', null);

    expect(await signedIn).toEqual(marcus);
    expect(auth.user()).toEqual(marcus);
  });

  it('reports the API’s reason when sign-in is refused', async () => {
    const signedIn = auth.signIn('mlee', 'wrong');
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('POST', '/api/v1/auth/login', { title: 'The user name or password is incorrect.', status: 401 }, 401);

    await expect(signedIn).rejects.toThrow('The user name or password is incorrect.');
    expect(auth.user()).toBeNull();
  });

  it('signs out, then fetches a token for the signed-out visitor', async () => {
    const started = auth.initialize();
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await answer('GET', '/api/v1/me', marcus);
    await started;

    const signedOut = auth.signOut();
    await answer('POST', '/api/v1/auth/logout', null, 204);
    await answer('GET', '/api/v1/auth/antiforgery', null);
    await signedOut;

    expect(auth.user()).toBeNull();
  });
});
