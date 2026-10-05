import { InjectionToken, isDevMode } from '@angular/core';
import { version } from '../../package.json';

/** The client's version: package.json's, the one source for it. Only this field is bundled, not the rest of the file. */
export const appVersion: string = version;

/**
 * True in a development build (ng serve, and so dotnet run), false in the production build that dotnet publish ships.
 * The sign-in page shows the development tape on it. A token, so tests can be either; a server-side environment flag
 * can replace the build's answer later.
 */
export const DEVELOPMENT_BUILD = new InjectionToken<boolean>('DEVELOPMENT_BUILD', { providedIn: 'root', factory: () => isDevMode() });
