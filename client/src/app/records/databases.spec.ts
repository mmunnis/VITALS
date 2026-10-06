import { connectTo, dependents, inBatches, instanceText, isDatabase, isDatabaseServer, needingSystems, stepsIn, throughText } from './databases';
import { DATABASE_SERVER_TEMPLATE, HARBOR_ID, PAYROLL_DB_ID, PAYROLL_DB_LINKS, harbor, link, sqlclus01 } from './testing';

describe('database platforms', () => {
  it('know a database server and a database by their seeded templates, or by those templates’ names', () => {
    expect(isDatabaseServer(sqlclus01())).toBe(true);
    expect(isDatabaseServer({ kind: 'system', templateId: 't-own', templateName: 'Database server' })).toBe(true);
    expect(isDatabaseServer(harbor())).toBe(false);
    expect(isDatabaseServer({ kind: 'component', templateId: DATABASE_SERVER_TEMPLATE, templateName: 'Database server' })).toBe(false);
    expect([isDatabase('5EED0000-0000-7000-8000-000000000007', undefined), isDatabase('t-own', 'Database'), isDatabase('t-interface', 'Interface')]).toEqual([true, true, false]);
  });

  it('list who depends on a database, with each one’s class letter or template code', () => {
    expect(dependents(PAYROLL_DB_LINKS, PAYROLL_DB_ID, () => 'Interface')).toEqual([
      { id: HARBOR_ID, kind: 'system', name: 'Harbor HR', key: 'A', systemName: null, note: 'Pay runs live here.' },
      { id: '0199b1a0-0000-7000-8000-0000000000bb', kind: 'component', name: 'Payroll export feed', key: 'INT', systemName: 'Harbor HR', note: null },
    ]);
    expect(dependents([link({ id: 'x', recordId: PAYROLL_DB_ID, otherRecordId: 'ad', otherRecordName: 'Active Directory' })], PAYROLL_DB_ID, () => '')).toEqual([]);
  });

  it('gather the systems that need the databases, a component counting for its system', () => {
    const permits = link({ id: 'd3', recordId: 'permits-db', direction: 'incoming', otherRecordId: 'portal', otherRecordName: 'Permit Portal', otherRecordClassCode: 'A' });
    const both = link({ id: 'd4', recordId: 'permits-db', direction: 'incoming', otherRecordId: HARBOR_ID, otherRecordName: 'Harbor HR', otherRecordClassCode: 'A' });

    expect(needingSystems([...PAYROLL_DB_LINKS, permits, both], [{ id: PAYROLL_DB_ID, name: 'Payroll database' }, { id: 'permits-db', name: 'Permits database' }])).toEqual([
      { id: HARBOR_ID, name: 'Harbor HR', classCode: 'A', through: ['Payroll database', 'Permits database'], components: ['Payroll export feed'] },
      { id: 'portal', name: 'Permit Portal', classCode: 'A', through: ['Permits database'], components: [] },
    ]);
    expect(throughText(['Payroll database', 'Permits database'])).toBe('the Payroll database and the Permits database');
  });

  it('say where to connect, and a database’s instance with its port', () => {
    expect(connectTo(sqlclus01())).toEqual({ host: 'sqlclus01.corp.riverton.example', note: 'Generic host name. Instance MSSQLSERVER on port 1433.' });
    expect(connectTo(harbor())).toBeNull();
    expect(instanceText('mssqlserver', sqlclus01())).toBe('Instance mssqlserver, port 1433');
    expect(instanceText('REPORTING', sqlclus01())).toBe('Instance REPORTING');
    expect(instanceText(null, sqlclus01())).toBeNull();
  });

  it('count the steps of a numbered procedure', () => {
    expect([stepsIn('<ol><li>a</li><li>b <code>c</code></li></ol>'), stepsIn('<p>Call Nadia.</p>'), stepsIn(null)]).toEqual([2, null, null]);
  });

  it('read many databases four at a time, keeping their order', async () => {
    let running = 0;
    let most = 0;
    const read = async (n: number) => {
      running++;
      most = Math.max(most, running);
      await new Promise((resolve) => setTimeout(resolve, 0));
      running--;
      return n * 10;
    };

    expect(await inBatches([1, 2, 3, 4, 5, 6, 7, 8, 9], 4, read)).toEqual([10, 20, 30, 40, 50, 60, 70, 80, 90]);
    expect(most).toBe(4);
  });
});
