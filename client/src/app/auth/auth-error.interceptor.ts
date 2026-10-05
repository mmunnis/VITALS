import { HttpErrorResponse, type HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService, SESSION_REQUEST } from './auth.service';
import { signInReasons } from './sign-in-reason';

/**
 * A 401 from the API means the session has ended (it timed out, or an administrator deactivated the account): forget
 * the user and go to the sign-in page, which says the session ended (`reason=expired`) and returns here afterwards. The
 * session's own requests (sign-in, startup) handle their 401s themselves. Only requests to the API count: a 401 from
 * another site or another path says nothing about this session.
 */
export const authErrorInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && isApiRequest(request.url) && !request.context.get(SESSION_REQUEST)) {
        auth.signedOut();
        if (!router.url.startsWith('/sign-in')) {
          void router.navigate(['/sign-in'], { queryParams: { returnUrl: router.url, reason: signInReasons.expired } });
        }
      }

      return throwError(() => error);
    }),
  );
};

/** True for a URL on the app's own origin under /api/, however it is written (relative or absolute). */
export function isApiRequest(url: string): boolean {
  try {
    const target = new URL(url, window.location.href);
    return target.origin === window.location.origin && target.pathname.startsWith('/api/');
  } catch {
    return false;
  }
}
