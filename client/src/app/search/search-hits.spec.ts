import { formatMoment } from '../shared/dates';
import { extensionOf, fileKind, hitView, hostView, keyPlate, termsOf } from './search-hits';
import { ALIAS, FEED, FEED_ID, HARBOR, HARBOR_ALIAS, HARBOR_ID, HARBOR_TYPO, HOSTILE, KB31, PEOPLE, QUICK_HOST, RUNBOOK_PAGE, SERVER, SHEET } from './testing';

const text = (runs: readonly { text: string }[]) => runs.map((run) => run.text).join('');
const marks = (runs: readonly { text: string; mark: boolean }[]) => runs.filter((run) => run.mark).map((run) => run.text);

describe('search hits', () => {
  it('shows a system found by its name with what it is and where it sits, its description as its text', () => {
    const view = hitView(HARBOR, 'harb');

    expect(view.tag).toEqual({ icon: 'systems', label: 'System' });
    expect(marks(view.title)).toEqual(['Harb']);
    expect(view.where).toEqual(['Vended system', 'Class A', 'Dana Whitfield']);
    expect(text(view.snippet)).toBe('Cloud HR and payroll platform used by all 1,900 county employees.');
    expect(view.lead).toBeNull();
    expect(view.link).toEqual({ commands: ['/systems', HARBOR_ID], fragment: undefined });
    expect(view.why).toBe('Name');
    expect(view.close).toBe(false);
    expect(view.terms).toBeNull();
    expect(view.spoken).toBe('Harbor HR, class A system. Matched: name.');
  });

  it('says what a system is also known as when its alias matched', () => {
    const view = hitView(HARBOR_ALIAS, 'hris');

    expect(view.lead).toBe('Also known as');
    expect(marks(view.snippet)).toEqual(['HRIS']);
  });

  it('places a component in its system, by its template, with the samples’ wording of the reason', () => {
    const view = hitView(FEED, 'payroll');

    expect(view.tag).toEqual({ icon: 'layers', label: 'Component' });
    expect(view.where).toEqual(['Harbor HR', 'Interface component']);
    expect(marks(view.snippet)).toEqual(['payroll']);
    expect(view.why).toBe('In short description');
    expect(view.link.commands).toEqual(['/components', FEED_ID]);
    expect(view.spoken).toBe('Payroll export feed, interface in Harbor HR. Matched: in short description. Sends the payroll file from Harbor HR to the bank every night.');
  });

  it('opens a knowledge entry at its anchor, with its number, first text and exact reason', () => {
    const view = hitView(KB31, 'kb31');

    expect(view.number).toBe('0031');
    expect(view.where).toEqual(['Harbor HR', 'Payroll export feed', 'Knowledge entry']);
    expect(text(view.snippet)).toContain('Connection timed out');
    expect(text(view.short)).toBe(`Harbor HR › Payroll export feed · ${formatMoment('2026-09-12T15:00:00Z')}`);
    expect(view.link).toEqual({ commands: ['/components', FEED_ID], fragment: 'kb-0031' });
    expect(view.spoken).toBe('KB-0031 Payroll export fails with SFTP timeout, on Harbor HR › Payroll export feed. Matched: exact kb number.');
  });

  it('shows a server by its host name, monospaced, with the host’s parts marked as one, and what and where it is', () => {
    const view = hitView(SERVER, 'hrsql-p01');

    expect(view.tag).toEqual({ icon: 'server', label: 'Server' });
    expect(view.mono).toBe(true);
    expect(marks(view.title)).toEqual(['hrsql-p01']);
    expect(text(view.snippet)).toBe('Server in Harbor HR · Production · 10.20.6.30');
    expect(view.where).toEqual(['Harbor HR', 'Environments', 'Production']);
    expect(view.link.fragment).toBeUndefined();
    expect(view.spoken).toBe('hrsql-p01.corp.riverton.example, server in Harbor HR, Production. Matched: exact host name.');
    expect(marks(hitView({ ...SERVER, reason: 'IP address' }, '10.20.6.30').snippet)).toEqual(['10.20.6.30']);
  });

  it('shows a DNS alias by its own name, with the server it points at', () => {
    const view = hitView(ALIAS, 'hrsql-p02');

    expect(view.tag).toEqual({ icon: 'server', label: 'DNS alias' });
    expect(text(view.title)).toBe('hrsql-p02.corp.riverton.example');
    expect(marks(view.title)).toEqual(['hrsql-p02']);
    expect(text(view.snippet)).toBe('DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01 · Production');
    expect(view.spoken).toBe('hrsql-p02.corp.riverton.example, DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01, Production. Matched: exact host name.');
  });

  it('says how many of the query’s terms a hit matched, when it has two or more', () => {
    expect(termsOf({ ...FEED, termsMatched: 2, termsTotal: 2 })).toBe('Both terms');
    expect(termsOf({ ...FEED, termsMatched: 3, termsTotal: 3 })).toBe('All 3 terms');
    expect(termsOf({ ...FEED, termsMatched: 2, termsTotal: 3 })).toBe('2 of 3 terms');
    expect(termsOf({ ...FEED, termsMatched: 1, termsTotal: 1 })).toBeNull();
    expect(termsOf({ ...KB31, termsMatched: 1, termsTotal: 2 })).toBeNull();
  });

  it('shows an attachment’s page or sheet, and opens the record at its attachments', () => {
    const page = hitView(RUNBOOK_PAGE, 'cutover');
    const sheet = hitView(SHEET, 'cutover');

    expect(page.part).toEqual({ key: 'Page', value: '3' });
    expect(page.spoken).toBe('harbor-payroll-runbook.pdf, attached to Harbor HR › Payroll export feed. Matched: in harbor-payroll-runbook.pdf, page 3. Run the cutover after the bank confirms.');
    expect(page.whyShort).toBe('Page 3');
    expect(page.why).toBe('In harbor-payroll-runbook.pdf, page 3');
    expect(page.where).toEqual(['Harbor HR', 'Payroll export feed', 'Attachments']);
    expect(page.link).toEqual({ commands: ['/components', FEED_ID], fragment: 'sec-panel-attachments' });
    expect(sheet.part).toEqual({ key: 'Sheet', value: 'Hosts' });
    expect(sheet.whyShort).toBe('Sheet Hosts');
    expect(hitView({ ...RUNBOOK_PAGE, title: 'deck.pptx', attachment: { ...RUNBOOK_PAGE.attachment!, fileName: 'deck.pptx', page: 2 } }, 'x').part).toEqual({ key: 'Slide', value: '2' });
  });

  it('says what a file is and its size when its name matched', () => {
    const view = hitView({ ...RUNBOOK_PAGE, title: 'harbor-architecture.png', attachment: { ...RUNBOOK_PAGE.attachment!, fileName: 'harbor-architecture.png', page: null, sizeBytes: 188_416 }, reason: 'File name' }, 'harb');
    const pdf = hitView({ ...RUNBOOK_PAGE, attachment: { ...RUNBOOK_PAGE.attachment!, page: null }, reason: 'File name' }, 'runbook');

    expect(view.part).toBeNull();
    expect(text(view.snippet)).toBe('PNG image · 184 KB. Pictures are found by their file name only.');
    expect(text(view.short)).toBe('PNG image · 184 KB');
    expect(text(pdf.snippet)).toBe('PDF · 640 KB');
    expect(text(hitView(SHEET, 'cutover').short)).toBe('Cutover window Mar 14');
    expect(fileKind('notes.MD')).toBe('Markdown file');
    expect(fileKind('setup.exe')).toBe('File');
    expect(extensionOf('archive.tar.GZ')).toBe('gz');
    expect(extensionOf('README')).toBe('');
  });

  it('marks a hit found only by a close spelling', () => {
    expect(hitView(HARBOR_TYPO, 'harbr').close).toBe(true);
    expect(hitView(HARBOR_TYPO, 'harbr').spoken).toBe('Harbor HR, class A system. Matched: name, close spelling.');
    expect(hitView(HARBOR, 'harb').close).toBe(false);
  });

  it('keeps hostile text as text', () => {
    const view = hitView(HOSTILE, 'payroll');

    expect(text(view.title)).toBe('<img src=x onerror=alert(1)>');
    expect(text(view.snippet)).toBe('<img src=x onerror=alert(1)> payroll <script>alert(2)</script>');
    expect(view.tag.label).toBe('Field');
  });

  it('gives each quick result its plate', () => {
    expect(keyPlate(HARBOR)).toEqual({ kind: 'sys', text: 'A' });
    expect(keyPlate(FEED)).toEqual({ kind: 'comp', text: 'IFC' });
    expect(keyPlate(KB31)).toEqual({ kind: 'kb', text: '0031' });
    expect(keyPlate(RUNBOOK_PAGE)).toEqual({ kind: 'file', text: 'pdf', picture: false });
    expect(keyPlate(SERVER, true)).toEqual({ kind: 'host', text: '' });
    expect(keyPlate(PEOPLE)).toEqual({ kind: 'sys', text: 'C' });
  });

  it('says what and where a host is, its environment, and its address when that matched', () => {
    const view = hostView({ host: 'hrsql-p01.corp.riverton.example', hit: { ...SERVER, record: FEED.record, snippet: '<mark>hrsql-p0</mark>1.corp.riverton.example' } }, 'hrsql-p0');
    const byAddress = hostView({ host: '10.20.6.30', hit: { ...SERVER, reason: 'IP address', snippet: '<mark>10.20</mark>.6.30' } }, '10.20');
    const alias = hostView({ host: 'hrsql-p02.corp.riverton.example', hit: { ...ALIAS, snippet: '<mark>hrsql-p02</mark>.corp.riverton.example' } }, 'hrsql-p02');

    expect([view.before, view.aliasOf, view.after]).toEqual(['Server in', null, ['Production']]);
    expect(view.spoken).toBe('hrsql-p01.corp.riverton.example, server in Harbor HR › Payroll export feed, Production. Matched: exact host name.');
    expect(view.place).toEqual(['Harbor HR', 'Payroll export feed']);
    expect(marks(view.host)).toEqual(['hrsql-p0']);
    expect(byAddress.after).toEqual(['Production', '10.20.6.30']);
    expect([alias.before, alias.aliasOf, alias.place]).toEqual(['DNS alias of', 'sqlclus01-n1.corp.riverton.example', ['SQLCLUS01']]);
    expect(alias.spoken).toBe('hrsql-p02.corp.riverton.example, DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01, Production. Matched: exact host name.');
    expect(hostView({ ...QUICK_HOST, hit: { ...QUICK_HOST.hit, field: { ...SERVER.field!, type: 'hostName', label: 'DNS aliases' }, host: null } }, 'harb').before).toBe('DNS aliases of');
  });
});
