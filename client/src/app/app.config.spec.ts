import { TestBed } from '@angular/core/testing';
import { startSession } from './app.config';
import { AuthService } from './auth/auth.service';
import { PreferencesService } from './preferences/preferences.service';

describe('startSession', () => {
  it('finds out who is signed in, then reads their preferences, before the first screen', async () => {
    const order: string[] = [];
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { initialize: vi.fn(async () => order.push('session')) } },
        { provide: PreferencesService, useValue: { load: vi.fn(async () => order.push('preferences')) } },
      ],
    });

    await TestBed.runInInjectionContext(startSession);

    expect(order).toEqual(['session', 'preferences']);
  });
});
