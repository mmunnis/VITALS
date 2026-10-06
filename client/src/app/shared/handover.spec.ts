import { TestBed } from '@angular/core/testing';
import { Handover } from './handover';

describe('Handover', () => {
  it('gives what was left to the page of that record, once', () => {
    const handover = TestBed.inject(Handover);
    handover.give('0199B1A0-AAAA', 'created', true);

    expect(handover.take('other', 'created')).toBeNull();
    expect(handover.take('0199b1a0-aaaa', 'upgraded')).toBeNull();
    expect(handover.take('0199b1a0-aaaa', 'created')).toBe(true);
    expect(handover.take('0199b1a0-aaaa', 'created')).toBeNull();
  });

  it('keeps only the last thing left', () => {
    const handover = TestBed.inject(Handover);
    handover.give('a', 'created', true);
    handover.give('b', 'upgraded', { to: 2 });

    expect(handover.take('a', 'created')).toBeNull();
    expect(handover.take('b', 'upgraded')).toEqual({ to: 2 });
  });
});
