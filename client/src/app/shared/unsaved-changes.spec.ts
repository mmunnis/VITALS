import { TestBed } from '@angular/core/testing';
import { UnsavedChanges, type UnsavedWork } from './unsaved-changes';

describe('UnsavedChanges', () => {
  function work(dirty: boolean, leave: boolean): UnsavedWork & { asked: number } {
    const w = { asked: 0, hasUnsavedChanges: () => dirty, confirmLeave: async () => (w.asked++, leave) };
    return w;
  }

  it('lets people leave when nothing is unsaved', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    expect(await unsaved.canLeave()).toBe(true);

    const clean = work(false, false);
    unsaved.register(clean);
    expect(await unsaved.canLeave()).toBe(true);
    expect(clean.asked).toBe(0);
  });

  it('asks the screen with unsaved work each time', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    const staying = work(true, false);
    const done = unsaved.register(staying);
    expect(await unsaved.canLeave()).toBe(false);
    expect(await unsaved.canLeave()).toBe(false);
    expect(staying.asked).toBe(2);
    done();

    const leaving = work(true, true);
    unsaved.register(leaving);
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(1);
  });

  it('doesn’t ask the navigation after Sign out again, unless signing out failed', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    const leaving = work(true, true);
    unsaved.register(leaving);

    expect(await unsaved.release()).toBe(true);
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(1);
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(2);

    expect(await unsaved.release()).toBe(true);
    unsaved.keep();
    expect(await unsaved.canLeave()).toBe(true);
    expect(leaving.asked).toBe(4);
  });

  it('forgets a screen when it goes', async () => {
    const unsaved = TestBed.inject(UnsavedChanges);
    const done = unsaved.register(work(true, false));
    done();
    expect(await unsaved.canLeave()).toBe(true);
  });
});
