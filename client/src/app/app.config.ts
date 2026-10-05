import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { type ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { authErrorInterceptor } from './auth/auth-error.interceptor';
import { AuthService } from './auth/auth.service';
import { VitalsTitleStrategy } from './title-strategy';

/**
 * How the app talks to the API. Angular's XSRF support reads the API's XSRF-TOKEN cookie and sends it as X-XSRF-TOKEN
 * on every request that is not a GET or HEAD (POST, PUT, PATCH and DELETE) to the app's own origin, whether the URL is
 * relative or absolute; requests to other origins never get it. These are Angular's default names, stated here because
 * the API relies on them (spec 5). A 401 from the API sends the user to sign in.
 */
export const apiHttpProviders = provideHttpClient(
  withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
  withInterceptors([authErrorInterceptor]),
);

/** Standalone and zoneless (the Angular 22 default). Before the first screen, the app finds out who is signed in. */
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    { provide: TitleStrategy, useClass: VitalsTitleStrategy },
    apiHttpProviders,
    provideAppInitializer(() => inject(AuthService).initialize()),
  ],
};
