import { PlatformLocation } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { apiHttpProviders } from '../app.config';

/** The API's antiforgery check relies on the app sending the XSRF-TOKEN cookie back as X-XSRF-TOKEN (spec 5). */
describe('XSRF header', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), apiHttpProviders, provideHttpClientTesting()],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    document.cookie = 'XSRF-TOKEN=token-from-the-api; path=/';
  });

  afterEach(() => {
    document.cookie = 'XSRF-TOKEN=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/';
    http.verify();
  });

  it('is sent on unsafe requests to the API', () => {
    client.post('/api/v1/systems', {}).subscribe();
    client.put('/api/v1/systems/1', {}).subscribe();
    client.patch('/api/v1/systems/1', {}).subscribe();
    client.delete('/api/v1/links/1').subscribe();

    const requests = http.match(() => true);
    expect(requests.map((request) => request.request.method)).toEqual(['POST', 'PUT', 'PATCH', 'DELETE']);
    for (const request of requests) {
      expect(request.request.headers.get('X-XSRF-TOKEN')).toBe('token-from-the-api');
      request.flush(null);
    }
  });

  it('is sent to the app’s own origin even when the URL is absolute', () => {
    // Angular compares with its own platform location, which a test environment fakes (http://_empty_), not jsdom's.
    const origin = new URL(TestBed.inject(PlatformLocation).href).origin;
    client.post(`${origin}/api/v1/systems`, {}).subscribe();

    const requests = http.match(() => true);
    expect(requests).toHaveLength(1);
    expect(requests[0]!.request.headers.get('X-XSRF-TOKEN')).toBe('token-from-the-api');
    requests[0]!.flush(null);
  });

  it('is not sent on reads', () => {
    client.get('/api/v1/systems').subscribe();
    client.head('/api/v1/systems').subscribe();

    const requests = http.match(() => true);
    expect(requests).toHaveLength(2);
    for (const request of requests) {
      expect(request.request.headers.has('X-XSRF-TOKEN')).toBe(false);
      request.flush(null);
    }
  });

  it('is not sent to other sites, however the address is written', () => {
    client.post('https://example.org/collect', {}).subscribe();
    client.post('//example.org/collect', {}).subscribe();
    client.post('http://example.org:8443/collect', {}).subscribe();

    const requests = http.match(() => true);
    expect(requests).toHaveLength(3);
    for (const request of requests) {
      expect(request.request.headers.has('X-XSRF-TOKEN')).toBe(false);
      request.flush(null);
    }
  });
});
