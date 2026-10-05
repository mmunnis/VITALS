import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import type { MeResponse } from '../api/types';
import { AuthService } from '../auth/auth.service';
import { Placeholder } from './placeholder';
import { Shell } from './shell';

describe('Shell', () => {
  const user = signal<MeResponse | null>({ id: '1', userName: 'mlee', displayName: 'Marcus Lee', roles: ['Reader', 'Editor'] });
  const signOut = vi.fn().mockResolvedValue(undefined);

  beforeEach(async () => {
    signOut.mockClear();
    await TestBed.configureTestingModule({
      imports: [Shell],
      providers: [
        provideRouter([
          {
            path: '',
            component: Shell,
            children: [
              { path: 'systems', component: Placeholder, data: { heading: 'Systems' } },
              { path: 'knowledge', component: Placeholder, data: { heading: 'Knowledge' } },
            ],
          },
        ], withComponentInputBinding()),
        { provide: AuthService, useValue: { user, signOut } },
      ],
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

  it('signs out and goes to the sign-in page, which says the user is signed out', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!.click();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith('/sign-in?reason=signed-out');
  });

  it('hides the visible name and role from screen readers, which hear them once in the “Signed in as” text', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(page.querySelector('.user__txt')?.getAttribute('aria-hidden')).toBe('true');
    expect(page.querySelector('.sr-only')?.textContent).toBe('Signed in as Marcus Lee, Editor');
  });

  it('starts with a link that skips the rail and moves focus to the screen', async () => {
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    const skip = page.querySelector<HTMLAnchorElement>('.skip-link')!;
    const url = TestBed.inject(Router).url;

    expect(page.querySelector('.app')!.firstElementChild).toBe(skip);
    expect(skip.textContent?.trim()).toBe('Skip to content');
    skip.click();
    await fixture.whenStable();

    expect(document.activeElement).toBe(page.querySelector('main'));
    expect(TestBed.inject(Router).url).toBe(url);
  });

  it('moves focus to the new screen’s heading after a navigation', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/systems');
    await harness.navigateByUrl('/knowledge');
    await harness.fixture.whenStable();

    expect(document.activeElement?.tagName).toBe('H1');
    expect(document.activeElement?.textContent).toBe('Knowledge');
  });

  it('signs out once, however often the button is pressed', async () => {
    let finish!: () => void;
    signOut.mockReturnValueOnce(new Promise<void>((resolve) => (finish = resolve)));
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar .btn')!;

    button.click();
    button.click();
    await fixture.whenStable();
    expect(button.disabled).toBe(true);
    finish();
    await fixture.whenStable();

    expect(signOut).toHaveBeenCalledTimes(1);
  });
});
