import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { type SignInSettings, type SignInSettingsRequest, type SignInTest, type SignInTestRequest, apiBase } from '../api/types';

/**
 * The Sign-in page's API (sub-project 6, for Administrators): the settings with how sign-in stands (`GET settings/sign-in`),
 * saving them with the version read (`PUT`), and testing the connection to Microsoft (`POST settings/sign-in/test`).
 */
@Injectable({ providedIn: 'root' })
export class SignInSettingsService {
  private readonly http = inject(HttpClient);

  get(): Promise<SignInSettings> {
    return firstValueFrom(this.http.get<SignInSettings>(`${apiBase}/settings/sign-in`));
  }

  save(request: SignInSettingsRequest): Promise<SignInSettings> {
    return firstValueFrom(this.http.put<SignInSettings>(`${apiBase}/settings/sign-in`, request));
  }

  test(request: SignInTestRequest): Promise<SignInTest> {
    return firstValueFrom(this.http.post<SignInTest>(`${apiBase}/settings/sign-in/test`, request));
  }
}
