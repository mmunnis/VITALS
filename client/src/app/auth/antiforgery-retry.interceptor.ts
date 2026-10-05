import { HttpClient, HttpContext, HttpErrorResponse, type HttpInterceptorFn, HttpXsrfTokenExtractor } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { type Observable, catchError, finalize, map, share, switchMap, throwError } from 'rxjs';
import { apiBase } from '../api/types';
import { isApiRequest } from './auth-error.interceptor';
import { SESSION_REQUEST } from './auth.service';

/**
 * The title of the API's 400 for a missing or stale antiforgery token: `AntiforgeryMiddleware.Title` in
 * src/Vitals.Api/Auth/Antiforgery.cs. The title is the contract, so a test on each side pins it; change both together.
 */
export const ANTIFORGERY_TITLE = 'The antiforgery token is missing or out of date. Fetch GET /api/v1/auth/antiforgery and try again.';

/**
 * Fetches a fresh antiforgery token (the API sets it as a cookie). Requests refused together share one fetch: while
 * one is on its way, another refused request waits for it instead of starting its own.
 */
@Injectable({ providedIn: 'root' })
export class AntiforgeryRefresh {
  private readonly http = inject(HttpClient);
  private inFlight: Observable<void> | null = null;

  refresh(): Observable<void> {
    this.inFlight ??= this.http.get<void>(`${apiBase}/auth/antiforgery`, { context: new HttpContext().set(SESSION_REQUEST, true) }).pipe(
      map(() => undefined),
      finalize(() => {
        this.inFlight = null;
      }),
      share(),
    );
    return this.inFlight;
  }
}

/**
 * A token can go stale while a page is open (the server's keys changed, or another tab signed in as someone else).
 * When an unsafe request to the API (POST, PUT, PATCH or DELETE) is refused with exactly that 400, fetch a fresh token
 * and send the request once more with it. A second refusal reaches the caller like any other error.
 */
export const antiforgeryRetryInterceptor: HttpInterceptorFn = (request, next) => {
  if (['GET', 'HEAD', 'OPTIONS', 'TRACE'].includes(request.method) || !isApiRequest(request.url)) {
    return next(request);
  }

  const refresh = inject(AntiforgeryRefresh);
  const tokens = inject(HttpXsrfTokenExtractor);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (!isStaleToken(error)) {
        return throwError(() => error);
      }

      return refresh.refresh().pipe(
        switchMap(() => {
          const token = tokens.getToken();
          return next(token ? request.clone({ setHeaders: { 'X-XSRF-TOKEN': token } }) : request);
        }),
      );
    }),
  );
};

function isStaleToken(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === 400 &&
    typeof error.error === 'object' &&
    error.error !== null &&
    (error.error as { title?: unknown }).title === ANTIFORGERY_TITLE
  );
}
