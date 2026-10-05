import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Shell } from './shell';

describe('Shell', () => {
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Shell],
      providers: [provideRouter([]), { provide: AuthService, useValue: { user, signOut } }],
    }).compileComponents();
  });

  it('shows who is signed in and the main screens', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__name')?.textContent).toBe('Marcus Lee');
    expect(page.querySelector('.user__role')?.textContent).toBe('Editor');
    expect(page.querySelector('.avatar')?.textContent).toBe('ML');
    expect([...page.querySelectorAll('.rail__link')].map((link) => link.textContent?.trim())).toEqual(['Dashboard', 'Systems', 'Knowledge', 'Search']);
  });

  it('signs out and goes to the sign-in page', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith('/sign-in');
  });
});
