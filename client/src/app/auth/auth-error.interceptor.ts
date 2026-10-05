import { HttpErrorResponse, type HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService, SESSION_REQUEST } from './auth.service';

/**
 * A 401 from the API means the session has ended (it timed out, or an administrator deactivated the account): forget
 * the user and go to the sign-in page, which returns here afterwards. The session's own requests (sign-in, startup)
 * handle their 401s themselves.
 */
export const authErrorInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && !request.context.get(SESSION_REQUEST)) {
        auth.signedOut();
        if (!router.url.startsWith('/sign-in')) {
          void router.navigate(['/sign-in'], { queryParams: { returnUrl: router.url } });
        }
      }

      return throwError(() => error);
    }),
  );
};
