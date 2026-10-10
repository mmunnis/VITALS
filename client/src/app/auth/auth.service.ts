import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpContext, HttpContextToken, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { apiBase, type LoginRequest, type MeResponse, type ProblemDetails, type SignInOptions } from '../api/types';

/** What the sign-in page offers when the API can't say: passwords, as before single sign-on. */
const LOCAL_ONLY: SignInOptions = { mode: 'local', microsoft: false, tenantName: null, microsoftAccount: null };

/** Marks the session's own requests, whose 401 means "signed out" rather than "send the user to sign in". */
export const SESSION_REQUEST = new HttpContextToken<boolean>(() => false);

/**
 * The signed-in user, and signing in and out. The API is cookie-authenticated and checks an antiforgery token on every
 * POST, PUT and DELETE: GET auth/antiforgery sets the XSRF-TOKEN cookie, which Angular copies into the X-XSRF-TOKEN
 * header (provideHttpClient's XSRF support). The token is bound to the user, so it is fetched at startup and again
 * after every sign-in and sign-out.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<MeResponse | null>(null);

  /** The signed-in user, or null. */
  readonly user = this.current.asReadonly();

  readonly isSignedIn = computed(() => this.current() !== null);

  /** At startup: fetch a token, then ask who is signed in. Never fails: an API that can't be reached means signed out. */
  async initialize(): Promise<void> {
    try {
      await this.refreshToken();
      this.current.set(await firstValueFrom(this.http.get<MeResponse>(`${apiBase}/me`, this.session())));
    } catch {
      this.current.set(null);
    }
  }

  /** Signs in, or throws an Error whose message is the API's reason ("The user name or password is incorrect."). */
  async signIn(userName: string, password: string): Promise<MeResponse> {
    const body: LoginRequest = { userName, password };
    let user: MeResponse;
    try {
      await this.refreshToken();
      user = await firstValueFrom(this.http.post<MeResponse>(`${apiBase}/auth/login`, body, this.session()));
    } catch (error) {
      throw new Error(problemTitle(error) ?? 'Sign-in failed. Check your connection and try again.', { cause: error });
    }

    this.current.set(user);
    // The sign-in response already carries a token for the new user; fetching one again makes sure of it.
    await this.refreshToken().catch(() => undefined);
    return user;
  }

  /**
   * How people sign in, for the sign-in page (sub-project 6): the mode, whether Microsoft sign-in can start, the tenant's
   * name, and the Microsoft account the last refused Microsoft sign-in in this browser named. Passwords only when the
   * API can't be reached.
   */
  async signInOptions(): Promise<SignInOptions> {
    try {
      return await firstValueFrom(this.http.get<SignInOptions>(`${apiBase}/auth/sign-in-options`, this.session()));
    } catch {
      return LOCAL_ONLY;
    }
  }

  /**
   * Sends the browser to Microsoft to sign in (the API redirects it there), coming back to `returnUrl`, or to the sign-in
   * page saying why not. `differentAccount` asks Microsoft to offer another account than the one it remembers.
   */
  startMicrosoft(returnUrl: string, differentAccount = false): void {
    const query = new URLSearchParams({ returnUrl });
    if (differentAccount) {
      query.set('prompt', 'select_account');
    }

    this.document.location.assign(`${apiBase}/auth/microsoft?${query.toString()}`);
  }

  /** Signs out of every session of this user. The local session ends even when the API can't be reached. */
  async signOut(): Promise<void> {
    try {
      await firstValueFrom(this.http.post<void>(`${apiBase}/auth/logout`, null, this.session()));
    } catch {
      // Signed out already, or unreachable: either way this browser's session is over.
    }

    this.current.set(null);
    await this.refreshToken().catch(() => undefined);
  }

  /** Forgets the user without asking the API, when a request finds the session has ended (a 401). */
  signedOut(): void {
    this.current.set(null);
  }

  private async refreshToken(): Promise<void> {
    await firstValueFrom(this.http.get<void>(`${apiBase}/auth/antiforgery`, this.session()));
  }

  private session() {
    return { context: new HttpContext().set(SESSION_REQUEST, true) };
  }
}

/** The title of a problem response (the API's message for the user), if the error is one. */
export function problemTitle(error: unknown): string | null {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    const title = (error.error as ProblemDetails).title;
    return typeof title === 'string' && title.length > 0 ? title : null;
  }

  return null;
}
