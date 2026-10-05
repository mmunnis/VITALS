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
    client.delete('/api/v1/links/1').subscribe();

    for (const request of http.match(() => true)) {
      expect(request.request.headers.get('X-XSRF-TOKEN')).toBe('token-from-the-api');
      request.flush(null);
    }
  });

  it('is not sent on reads, or to other sites', () => {
    client.get('/api/v1/systems').subscribe();
    client.post('https://example.org/collect', {}).subscribe();

    for (const request of http.match(() => true)) {
      expect(request.request.headers.has('X-XSRF-TOKEN')).toBe(false);
      request.flush(null);
    }
  });
});
