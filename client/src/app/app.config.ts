import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { type ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { antiforgeryRetryInterceptor } from './auth/antiforgery-retry.interceptor';
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { provideFieldTypes } from './fields/field-types';
import { PreferencesService } from './preferences/preferences.service';
import { VitalsTitleStrategy } from './title-strategy';

/**
 * How the app talks to the API. Angular's XSRF support reads the API's XSRF-TOKEN cookie and sends it as X-XSRF-TOKEN
 * on every request that is not a GET or HEAD (POST, PUT, PATCH and DELETE) to the app's own origin, whether the URL is
 * relative or absolute; requests to other origins never get it. These are Angular's default names, stated here because
 * the API relies on them (spec 5). A request refused for a stale token is retried once with a fresh one, and a 401
 * from the API sends the user to sign in.
 */
export const apiHttpProviders = provideHttpClient(
  withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
  withInterceptors([antiforgeryRetryInterceptor, authErrorInterceptor]),
);

/**
 * At startup: who is signed in, and then their preferences, so the theme applies before the first screen. Signing in
 * later reads them too (PreferencesService follows the session).
 */
export function startSession(): Promise<void> {
  const auth = inject(AuthService);
  const preferences = inject(PreferencesService);
  return auth.initialize().then(() => preferences.load());
}

/** Standalone and zoneless (the Angular 22 default). Before the first screen, the app finds out who is signed in. */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideFieldTypes(),
    provideAppInitializer(startSession),
  ],
};
