import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';
import { ANTIFORGERY_TITLE } from './antiforgery-retry.interceptor';

const stale = { title: ANTIFORGERY_TITLE, status: 400 };

describe('antiforgeryRetryInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting()] });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    document.cookie = 'XSRF-TOKEN=old-token; path=/';
  });

  afterEach(() => {
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
    http.verify();
  });

  /** The API's answer to the token fetch: a new cookie. */
  function issueToken(value: string): void {
    const fetch = http.expectOne({ method: 'GET', url: '/api/v1/auth/antiforgery' });
    document.cookie = `XSRF-TOKEN=${value}; path=/`;
    fetch.flush(null);
  }

  it('pins the API’s title for a stale token (AntiforgeryMiddleware.Title)', () => {
    expect(ANTIFORGERY_TITLE).toBe('The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.');
  });

  it('fetches a fresh token and sends the request again with it, once', () => {
    let answer: unknown;
    client.post('/api/v1/records/r-1/reviews', { note: 'Checked' }).subscribe((body) => (answer = body));

    const first = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/reviews' });
    expect(first.request.headers.get('X-XSRF-TOKEN')).toBe('old-token');
    first.flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('new-token');
    const second = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/reviews' });
    expect(second.request.headers.get('X-XSRF-TOKEN')).toBe('new-token');
    expect(second.request.body).toEqual({ note: 'Checked' });
    second.flush({ ok: true });

    expect(answer).toEqual({ ok: true });
  });

  it('shares one token fetch between requests refused together, and retries each once', () => {
    const answers: unknown[] = [];
    client.post('/api/v1/systems', { name: 'A' }).subscribe((body) => answers.push(body));
    client.put('/api/v1/me/preferences', { theme: 'dark' }).subscribe((body) => answers.push(body));

    http.expectOne({ method: 'POST', url: '/api/v1/systems' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('new-token');
    const post = http.expectOne({ method: 'POST', url: '/api/v1/systems' });
    const put = http.expectOne({ method: 'PUT', url: '/api/v1/me/preferences' });
    expect([post.request.headers.get('X-XSRF-TOKEN'), put.request.headers.get('X-XSRF-TOKEN')]).toEqual(['new-token', 'new-token']);
    post.flush('a');
    put.flush('b');

    expect(answers).toEqual(['a', 'b']);
  });

  it('fetches a token again for a refusal that comes after the last fetch finished', () => {
    client.post('/api/v1/systems', {}).subscribe();
    http.expectOne({ method: 'POST' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('one');
    http.expectOne({ method: 'POST' }).flush(null);

    client.post('/api/v1/systems', {}).subscribe();
    http.expectOne({ method: 'POST' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('two');
    http.expectOne({ method: 'POST' }).flush(null);
  });

  it('passes a second refusal on as an error, without trying a third time', () => {
    let failure: HttpErrorResponse | undefined;
    client.put('/api/v1/me/preferences', { theme: 'dark' }).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne({ method: 'PUT' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    issueToken('new-token');
    http.expectOne({ method: 'PUT' }).flush(stale, { status: 400, statusText: 'Bad Request' });

    expect(failure?.status).toBe(400);
    expect((failure?.error as { title: string }).title).toBe(ANTIFORGERY_TITLE);
  });

  it('leaves other 400s alone', () => {
    let failure: HttpErrorResponse | undefined;
    client.post('/api/v1/systems', {}).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne({ method: 'POST' }).flush({ title: 'One or more validation errors occurred.', errors: { name: ['Enter a name.'] } }, { status: 400, statusText: 'Bad Request' });

    expect(failure?.status).toBe(400);
    http.expectNone({ method: 'GET', url: '/api/v1/auth/antiforgery' });
  });

  it('never retries reads, or requests to anywhere but the API', () => {
    client.get('/api/v1/systems').subscribe({ error: () => undefined });
    client.post('https://example.org/api/v1/collect', {}).subscribe({ error: () => undefined });

    http.expectOne({ method: 'GET', url: '/api/v1/systems' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    http.expectOne({ method: 'POST', url: 'https://example.org/api/v1/collect' }).flush(stale, { status: 400, statusText: 'Bad Request' });

    http.expectNone({ method: 'GET', url: '/api/v1/auth/antiforgery' });
  });

  it('fails with the token fetch’s error when a fresh token can’t be fetched', () => {
    let failure: HttpErrorResponse | undefined;
    client.delete('/api/v1/links/l-1').subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http.expectOne({ method: 'DELETE' }).flush(stale, { status: 400, statusText: 'Bad Request' });
    http.expectOne({ method: 'GET', url: '/api/v1/auth/antiforgery' }).error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });

    expect(failure?.status).toBe(0);
  });

  /** A problem as the API sends it to a request that asked for a blob (an export). */
  function problemBlob(problem: object): Blob {
    return new Blob([JSON.stringify(problem)], { type: 'application/problem+json' });
  }

  it('reads a blob request’s refusal as JSON, so a stale token is retried and the file still arrives', async () => {
    let answer: Blob | undefined;
    client.post('/api/v1/records/r-1/export', { format: 'html' }, { responseType: 'blob' }).subscribe((body) => (answer = body));

    http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' }).flush(problemBlob(stale), { status: 400, statusText: 'Bad Request' });
    await vi.waitFor(() => http.expectOne({ method: 'GET', url: '/api/v1/auth/antiforgery' }).flush(null));
    const second = http.expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' });
    second.flush(new Blob(['<!doctype html>'], { type: 'text/html' }));

    await vi.waitFor(() => expect(answer?.type).toBe('text/html'));
  });

  it('hands the caller a blob request’s problem as JSON, with its title', async () => {
    let failure: HttpErrorResponse | undefined;
    client.post('/api/v1/records/r-1/export', { format: 'html' }, { responseType: 'blob' }).subscribe({ error: (error: HttpErrorResponse) => (failure = error) });

    http
      .expectOne({ method: 'POST', url: '/api/v1/records/r-1/export' })
      .flush(problemBlob({ title: 'This system or component does not exist.', status: 404 }), { status: 404, statusText: 'Not Found' });

    await vi.waitFor(() => expect(failure?.error).toEqual({ title: 'This system or component does not exist.', status: 404 }));
    expect(failure?.status).toBe(404);
  });
});
