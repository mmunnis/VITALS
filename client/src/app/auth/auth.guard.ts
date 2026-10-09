import { inject } from '@angular/core';
import { type CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Screens behind sign-in. A signed-out user goes to the sign-in page, which brings them back afterwards. */
export const authGuard: CanActivateFn = (_route, state) => {
  if (inject(AuthService).isSignedIn()) {
    return true;
  }

  return inject(Router).createUrlTree(['/sign-in'], { queryParams: { returnUrl: state.url } });
};

/** Screens for Administrators only (the admin pages): anyone else goes to the Administration overview, which says why. */
export const adminGuard: CanActivateFn = () =>
  inject(AuthService).user()?.roles.includes('Administrator') ? true : inject(Router).createUrlTree(['/admin']);

/** The sign-in page itself: a user who is already signed in goes to the app. */
export const signedOutGuard: CanActivateFn = () =>
  inject(AuthService).isSignedIn() ? inject(Router).createUrlTree(['/']) : true;

/**
 * Only paths inside the app: anything else (another site, a protocol-relative URL) returns to the start page. A browser
 * drops tabs and line breaks from a URL and reads a backslash as a slash, so `/<tab>/evil.com` and `/\evil.com` would
 * both mean `//evil.com`; those, other control characters and an escaped slash or backslash at the start are refused too.
 * Anything that isn't a string (a repeated query parameter arrives as an array) is refused as well.
 */
export function safeReturnUrl(returnUrl: unknown): string {
  if (typeof returnUrl !== 'string' || !returnUrl || !returnUrl.startsWith('/') || returnUrl.startsWith('//') || /^\/%(2f|5c)/i.test(returnUrl) || [...returnUrl].some(isUnsafeCharacter)) {
    return '/';
  }

  return returnUrl;
}

/** A control character, a space or a backslash. */
function isUnsafeCharacter(character: string): boolean {
  const code = character.charCodeAt(0);
  return code <= 0x20 || code === 0x7f || character === '\\';
}
