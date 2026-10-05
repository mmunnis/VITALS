import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { debounced } from './debounced';
import { highlight } from './highlight';

describe('highlight', () => {
  it('marks the first match, ignoring case and surrounding spaces', () => {
    expect(highlight('the HR system', ' hr ')).toEqual([
      { text: 'the ', mark: false },
      { text: 'HR', mark: true },
      { text: ' system', mark: false },
    ]);
    expect(highlight('HRIS', 'hris')).toEqual([{ text: 'HRIS', mark: true }]);
  });

  it('marks nothing without a match or a query', () => {
    expect(highlight('Harbor HR', 'payroll')).toEqual([{ text: 'Harbor HR', mark: false }]);
    expect(highlight('Harbor HR', '  ')).toEqual([{ text: 'Harbor HR', mark: false }]);
  });
});

describe('debounced', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('passes a value on once it has been still for the delay', () => {
    const source = signal('h');
    const settled = TestBed.runInInjectionContext(() => debounced(source, 250));

    source.set('hr');
    TestBed.tick();
    vi.advanceTimersByTime(200);
    source.set('hri');
    TestBed.tick();
    vi.advanceTimersByTime(200);
    expect(settled()).toBe('h');

    vi.advanceTimersByTime(50);
    expect(settled()).toBe('hri');
  });
});
