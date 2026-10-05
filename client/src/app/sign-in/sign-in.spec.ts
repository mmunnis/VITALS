import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { SignIn } from './sign-in';

describe('SignIn', () => {
  const signIn = vi.fn();

  beforeEach(async () => {
    signIn.mockReset();
    await TestBed.configureTestingModule({
      imports: [SignIn],
      providers: [provideRouter([]), { provide: AuthService, useValue: { signIn } }],
    }).compileComponents();
  });

  async function submit(userName: string, password: string, returnUrl?: string) {
    const fixture = TestBed.createComponent(SignIn);
    if (returnUrl) {
      fixture.componentRef.setInput('returnUrl', returnUrl);
    }

    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    for (const [id, value] of [['userName', userName], ['password', password]] as const) {
      const input = page.querySelector<HTMLInputElement>(`#${id}`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    return page;
  }

  it('signs in and returns to where the user was going', async () => {
    signIn.mockResolvedValue({ displayName: 'Marcus Lee' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await submit(' mlee ', 'Correct-Horse-9', '/systems');

    expect(signIn).toHaveBeenCalledWith('mlee', 'Correct-Horse-9');
    expect(navigate).toHaveBeenCalledWith('/systems');
  });

  it('shows why sign-in was refused', async () => {
    signIn.mockRejectedValue(new Error('The user name or password is incorrect.'));

    const page = await submit('mlee', 'wrong');

    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('The user name or password is incorrect.');
  });

  it('asks for both fields before calling the API', async () => {
    const page = await submit('mlee', '');

    expect(signIn).not.toHaveBeenCalled();
    expect(page.querySelector('[role=alert]')?.textContent?.trim()).toBe('Enter your user name and password.');
  });
});
