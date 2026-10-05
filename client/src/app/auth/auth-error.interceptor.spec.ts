import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { authErrorInterceptor } from './auth-error.interceptor';
import { AuthService, SESSION_REQUEST } from './auth.service';

describe('authErrorInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  const signedOut = vi.fn();
  const navigate = vi.fn().mockResolvedValue(true);
  let currentUrl = '/systems';

  beforeEach(() => {
    signedOut.mockClear();
    navigate.mockClear();
    currentUrl = '/systems';
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authErrorInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { signedOut } },
      ],
    });
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockImplementation(navigate);
    vi.spyOn(router, 'url', 'get').mockImplementation(() => currentUrl);
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends the user to sign in when the session has ended, saying so and where they were', () => {
    let failed = false;
    client.get('/api/v1/systems').subscribe({ error: () => (failed = true) });

    http.expectOne('/api/v1/systems').flush({ title: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(signedOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/sign-in'], { queryParams: { returnUrl: '/systems', reason: 'expired' } });
  });

  it('leaves the session’s own requests and other errors alone', () => {
    client.get('/api/v1/me', { context: new HttpContext().set(SESSION_REQUEST, true) }).subscribe({ error: () => undefined });
    client.get('/api/v1/systems').subscribe({ error: () => undefined });

    http.expectOne('/api/v1/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/api/v1/systems').flush(null, { status: 403, statusText: 'Forbidden' });

    expect(signedOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('forgets the user but stays put when already on the sign-in page', () => {
    currentUrl = '/sign-in?returnUrl=%2Fsystems';
    client.get('/api/v1/systems').subscribe({ error: () => undefined });

    http.expectOne('/api/v1/systems').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(signedOut).toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('only acts on requests to the API, not to other sites', () => {
    client.get('https://example.org/api/v1/systems').subscribe({ error: () => undefined });
    client.get('//example.org/api/v1/systems').subscribe({ error: () => undefined });
    client.get('/assets/logo.svg').subscribe({ error: () => undefined });

    http.expectOne('https://example.org/api/v1/systems').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('//example.org/api/v1/systems').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne('/assets/logo.svg').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(signedOut).not.toHaveBeenCalled();
    expect(navigate).not.toHaveBeenCalled();
  });

  it('also acts on a request to the API written with the app’s own address', () => {
    client.get(`${window.location.origin}/api/v1/systems`).subscribe({ error: () => undefined });

    http.expectOne(`${window.location.origin}/api/v1/systems`).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(signedOut).toHaveBeenCalled();
  });
});
