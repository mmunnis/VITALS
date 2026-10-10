import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type CreateUserRequest, type CreatedUser, type PasswordReset, type UpdateUserRequest, type UserDetail, type UserSummary, apiBase } from '../api/types';

/** VITALS answered without the password it made: nothing to show once. */
export const NO_PASSWORD = 'VITALS made a new password but didn’t send it, so it can’t be shown. Reset the password again.';

/**
 * Changes to accounts (the admin screens spec 3.2): creating one (VITALS makes its password, returned once), changing
 * its name, email, role or whether it can sign in, and resetting its password (made by VITALS, returned once). A change
 * reads the account again first and changes only what it means to, as `PUT users/{id}` saves every member: another
 * Administrator's change since the page was read is kept.
 */
@Injectable({ providedIn: 'root' })
export class AccountsService {
  private readonly http = inject(HttpClient);

  /** The account as it is, with one change: what `PUT users/{id}` needs (every member). */
  static change(user: UserSummary, change: Partial<UpdateUserRequest>): UpdateUserRequest {
    return { displayName: user.displayName, email: user.email, roles: [...user.roles], isActive: user.isActive, ...change };
  }

  create(request: CreateUserRequest): Promise<CreatedUser> {
    return firstValueFrom(this.http.post<CreatedUser>(`${apiBase}/users`, request));
  }

  /** The account as it is now, with the change. */
  async update(user: Pick<UserSummary, 'id' | 'userName'>, change: Partial<UpdateUserRequest>): Promise<UserSummary> {
    const now = await firstValueFrom(this.http.get<UserDetail>(`${apiBase}/users/by-name/${encodeURIComponent(user.userName)}`));
    return firstValueFrom(this.http.put<UserSummary>(`${apiBase}/users/${user.id}`, AccountsService.change(now.user, change)));
  }

  /** Unlinks the account from its Microsoft identity (sub-project 6): it links again at its next Microsoft sign-in. */
  unlink(id: string): Promise<UserSummary> {
    return firstValueFrom(this.http.delete<UserSummary>(`${apiBase}/users/${id}/microsoft-link`));
  }

  /** A new password VITALS makes, to show once; an answer without one is a failure (`NO_PASSWORD`). */
  async reset(id: string): Promise<string> {
    const reset = await firstValueFrom(this.http.post<PasswordReset>(`${apiBase}/users/${id}/reset-password`, {}));
    if (!reset.password) {
      throw new Error(NO_PASSWORD);
    }

    return reset.password;
  }
}
