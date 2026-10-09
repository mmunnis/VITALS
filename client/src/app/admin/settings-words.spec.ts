import { addressCheck, cycleCheck, defaultCycleWords } from './settings-words';

const cls = (code: string, days: number | null) => ({ code, label: code, sortOrder: 0, isActive: true, reviewCycleDays: days, inverseLabel: null });

describe('settings words', () => {
  it('takes a bare https origin, warns about plain http, and says what is wrong with the rest', () => {
    expect(addressCheck('https://vitals.riverton.example', true)).toEqual({ error: null, warning: null });
    expect(addressCheck('https://vitals.riverton.example/', true).error).toBeNull();
    expect(addressCheck('http://localhost:5000', true)).toEqual({ error: null, warning: 'Links will use plain HTTP, so anyone on the network can read where they go. Use https:// if VITALS has a certificate.' });
    expect(addressCheck('', true).error).toBe('Enter the public address. Reminders are on, and every email link needs it.');
    expect(addressCheck('  ', false)).toEqual({ error: null, warning: null });
    expect(addressCheck('vitals.riverton.example', true).error).toBe('Start with https:// so the address works as a link, for example https://vitals.example.org.');
    expect(addressCheck('https://vitals', true).error).toBe('That isn’t a full address. Use the name people type, like https://vitals.example.org.');
    expect(addressCheck('https://user@vitals.example.org', true).error).toBe('That isn’t a full address. Use the name people type, like https://vitals.example.org.');
    expect(addressCheck('https://vitals.example.org\\evil', true).error).toBe('Leave out “\\evil”. Use only the start of the address, up to the server’s name; VITALS adds the rest of each link.');
    expect(addressCheck('https://vitals.riverton.example/vitals', true).error).toBe('Leave out “/vitals”. Use only the start of the address, up to the server’s name; VITALS adds the rest of each link.');
  });

  it('takes a default cycle of 1 to 3650 days', () => {
    expect(cycleCheck('365')).toBeNull();
    expect(cycleCheck(' 1 ')).toBeNull();
    expect(cycleCheck('3650')).toBeNull();
    for (const bad of ['0', '3651', '', '12.5', 'a year']) {
      expect(cycleCheck(bad)).toBe('Use a whole number of days from 1 to 3650.');
    }
  });

  it('says which classes the default cycle applies to', () => {
    expect(defaultCycleWords([cls('A', 90), cls('B', 180)])).toBe('For a record whose class has no review cycle of its own. Every class has one at the moment, so this applies to no records.');
    expect(defaultCycleWords([cls('A', 90), cls('D', null)])).toBe('For a record whose class has no review cycle of its own: class D has none, so its systems use this.');
    expect(defaultCycleWords([cls('C', null), cls('D', null)])).toBe('For a record whose class has no review cycle of its own: classes C and D have none, so their systems use this.');
  });
});
