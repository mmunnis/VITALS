import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, TitleStrategy } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { VitalsTitleStrategy } from './title-strategy';

@Component({ template: '' })
class Blank {}

describe('VitalsTitleStrategy', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'systems', component: Blank, title: 'Systems' },
          { path: 'untitled', component: Blank },
          { path: 'search', component: Blank, title: 'Search', data: { titleQuery: 'q' } },
        ]),
        { provide: TitleStrategy, useClass: VitalsTitleStrategy },
      ],
    });
  });

  it('puts the screen’s name before the app’s', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/systems');

    expect(TestBed.inject(Title).getTitle()).toBe('Systems · VITALS');
  });

  it('puts what was searched for first on the Search page', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/search?q=%20payroll%20%20-sftp%20');
    expect(TestBed.inject(Title).getTitle()).toBe('payroll -sftp · Search · VITALS');

    await harness.navigateByUrl('/search');
    expect(TestBed.inject(Title).getTitle()).toBe('Search · VITALS');

    await harness.navigateByUrl('/systems?q=payroll');
    expect(TestBed.inject(Title).getTitle()).toBe('Systems · VITALS');
  });

  it('is just the app’s name on a screen without one', async () => {
    const harness = await RouterTestingHarness.create();

    await harness.navigateByUrl('/untitled');

    expect(TestBed.inject(Title).getTitle()).toBe('VITALS');
  });
});
