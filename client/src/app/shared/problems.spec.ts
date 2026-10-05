import { HttpErrorResponse } from '@angular/common/http';
import { actionFailure, isNotFound, loadFailure } from './problems';

function failure(status: number, title?: string): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: title ? { title, status } : null });
}

describe('problems', () => {
  it('says what failed when a read fails', () => {
    expect(loadFailure(failure(0))).toBe('VITALS couldn’t reach the server (network error). Check your connection, then try again.');
    expect(loadFailure(failure(503))).toBe('The server had a problem (error 503). Try again in a moment.');
    expect(loadFailure(failure(403))).toBe('Your role can’t see this. Ask a VITALS administrator if you need it.');
    expect(loadFailure(failure(400, 'Use a page size from 1 to 200.'))).toBe('Use a page size from 1 to 200.');
    expect(loadFailure(failure(418))).toBe('Something went wrong (error 418).');
    expect(loadFailure(new Error('boom'))).toBe('Something went wrong.');
  });

  it('says the role can’t do an action the API refused, and gives the API’s reason otherwise', () => {
    expect(actionFailure(failure(403), 'mark records reviewed')).toBe('Your role can’t mark records reviewed. Ask a VITALS administrator if you need to.');
    expect(actionFailure(failure(409, 'This record is archived. Restore it before reviewing it.'), 'mark records reviewed')).toBe(
      'This record is archived. Restore it before reviewing it.',
    );
  });

  it('knows a 404', () => {
    expect(isNotFound(failure(404))).toBe(true);
    expect(isNotFound(failure(500))).toBe(false);
  });
});
