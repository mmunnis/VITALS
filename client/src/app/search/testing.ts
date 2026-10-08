import type { QuickSearchResponse, SearchCounts, SearchHit, SearchResponse } from '../api/types';

/** Ids the hits below use. */
export const HARBOR_ID = '11111111-1111-4111-8111-111111111111';
export const FEED_ID = '22222222-2222-4222-8222-222222222222';
export const SQL_ID = '33333333-3333-4333-8333-333333333333';
export const PEOPLE_ID = '44444444-4444-4444-8444-444444444444';
export const CLUSTER_ID = '99999999-9999-4999-8999-999999999999';
export const INTERFACE_TEMPLATE = '5eed0000-0000-7000-8000-000000000003';
export const VENDED_TEMPLATE = '5eed0000-0000-7000-8000-000000000001';

const harborRecord: SearchHit['record'] = {
  id: HARBOR_ID,
  name: 'Harbor HR',
  kind: 'system',
  systemId: HARBOR_ID,
  systemName: 'Harbor HR',
  parentComponentId: null,
  parentComponentName: null,
  classCode: 'A',
  type: 'Vended',
  owner: 'Dana Whitfield',
  templateId: VENDED_TEMPLATE,
  template: 'Vended System',
  isArchived: false,
};

const feedRecord: SearchHit['record'] = {
  ...harborRecord,
  id: FEED_ID,
  name: 'Payroll export feed',
  kind: 'component',
  owner: null,
  templateId: INTERFACE_TEMPLATE,
  template: 'Interface',
};

function hit(overrides: Partial<SearchHit>): SearchHit {
  return {
    id: `record:${HARBOR_ID}`,
    kind: 'system',
    title: 'Harbor HR',
    record: harborRecord,
    field: null,
    knowledge: null,
    attachment: null,
    snippet: '<mark>Harbor</mark> HR',
    reason: 'Name',
    context: 'Cloud HR and payroll platform used by all 1,900 county employees.',
    exact: false,
    strength: 4,
    termsMatched: 1,
    termsTotal: 1,
    date: '2026-09-12T15:00:00Z',
    host: null,
    ...overrides,
  };
}

/** Harbor HR, found by its name ("harb"). */
export const HARBOR = hit({});

/** Harbor HR, found by its alias ("hris"). */
export const HARBOR_ALIAS = hit({ snippet: '<mark>HRIS</mark>', reason: 'Alias' });

/** Its payroll export feed, found in its short description. */
export const FEED = hit({
  id: `record:${FEED_ID}`,
  kind: 'component',
  title: 'Payroll export feed',
  record: feedRecord,
  snippet: 'Sends the <mark>payroll</mark> file from Harbor HR to the bank every night.',
  reason: 'Short description',
  context: 'Sends the payroll file from Harbor HR to the bank every night.',
  strength: 3,
});

/** KB-0031 on the feed, found by its number ("kb31"). */
export const KB31 = hit({
  id: 'knowledge:31',
  kind: 'knowledgeEntry',
  title: 'Payroll export fails with SFTP timeout',
  record: feedRecord,
  knowledge: { id: '55555555-5555-4555-8555-555555555555', number: 31, displayNumber: 'KB-0031' },
  snippet: 'Payroll export fails with SFTP timeout',
  reason: 'KB number',
  context: 'The nightly export job logs “Connection timed out (port 22)” and the bank reports a missing file.',
  exact: true,
});

/** A server of Harbor HR, found exactly by its host name. */
export const SERVER = hit({
  id: `field:${HARBOR_ID}:environments:1`,
  kind: 'field',
  title: 'hrsql-p01.corp.riverton.example',
  field: { key: 'environments', label: 'Environments', section: 'Environments', type: 'server', itemId: '66666666-6666-4666-8666-666666666666' },
  snippet: '<mark>hrsql</mark>-<mark>p01</mark>.corp.riverton.example',
  reason: 'Host name',
  context: null,
  exact: true,
  host: { name: 'hrsql-p01.corp.riverton.example', environment: 'Production', address: '10.20.6.30', aliasOf: null },
});

/** A server's DNS alias, found exactly by its first label ("hrsql-p02"). */
export const ALIAS = hit({
  id: `field:${CLUSTER_ID}:environments:1`,
  kind: 'field',
  title: 'sqlclus01-n1.corp.riverton.example',
  record: { ...harborRecord, id: CLUSTER_ID, systemId: CLUSTER_ID, name: 'SQLCLUS01', systemName: 'SQLCLUS01', type: 'Infrastructure', owner: 'Nadia Kerr' },
  field: { key: 'environments', label: 'Environments', section: 'Environments', type: 'server', itemId: '12121212-1212-4212-8212-121212121212' },
  snippet: 'sqlclus01-n1.corp.riverton.example',
  reason: 'Host name',
  context: null,
  exact: true,
  host: { name: 'hrsql-p02.corp.riverton.example', environment: 'Production', address: null, aliasOf: 'sqlclus01-n1.corp.riverton.example' },
});

/** A host found by its start in the quick results ("harb"). */
export const QUICK_HOST = {
  host: 'harbor.riverton.example',
  hit: hit({
    ...SERVER,
    title: 'harbor.riverton.example',
    snippet: '<mark>harb</mark>or.riverton.example',
    exact: false,
    host: { name: 'harbor.riverton.example', environment: 'Production', address: null, aliasOf: null },
  }),
};

/** Page 3 of the feed's runbook, found in its text ("cutover"). */
export const RUNBOOK_PAGE = hit({
  id: 'attachment:77777777-7777-4777-8777-777777777777:3',
  kind: 'attachment',
  title: 'harbor-payroll-runbook.pdf',
  record: feedRecord,
  attachment: { id: '77777777-7777-4777-8777-777777777777', fileName: 'harbor-payroll-runbook.pdf', page: 3, pageName: null, sizeBytes: 655_360 },
  snippet: 'Run the <mark>cutover</mark> after the bank confirms.',
  reason: 'In harbor-payroll-runbook.pdf, page 3',
  context: null,
  strength: 2,
});

/** A sheet of a workbook. */
export const SHEET = hit({
  id: 'attachment:88888888-8888-4888-8888-888888888888:2',
  kind: 'attachment',
  title: 'sftp-cutover.xlsx',
  record: feedRecord,
  attachment: { id: '88888888-8888-4888-8888-888888888888', fileName: 'sftp-cutover.xlsx', page: 2, pageName: 'Hosts', sizeBytes: 49_152 },
  snippet: '<mark>Cutover</mark> window Mar 14',
  reason: 'In sftp-cutover.xlsx, sheet Hosts',
  context: null,
  strength: 1,
});

/** Harbor HR found by a close spelling ("harbr"). */
export const HARBOR_TYPO = hit({ snippet: '<mark>Harbor</mark> HR' });

/** PeopleTrack, archived. */
export const PEOPLE = hit({
  id: `record:${PEOPLE_ID}`,
  title: 'PeopleTrack',
  record: { ...harborRecord, id: PEOPLE_ID, systemId: PEOPLE_ID, name: 'PeopleTrack', systemName: 'PeopleTrack', classCode: 'C', isArchived: true },
  snippet: '<mark>PeopleTrack</mark>',
  context: 'Payroll before Harbor HR (retired).',
});

/** A hit whose text would be markup if it were ever put into the page as HTML. */
export const HOSTILE = hit({
  id: 'field:hostile',
  kind: 'field',
  title: '<img src=x onerror=alert(1)>',
  field: { key: 'notes', label: 'Notes', section: 'Overview', type: 'text', itemId: null },
  snippet: '&lt;img src=x onerror=alert(1)&gt; <mark>payroll</mark> <script>alert(2)</script>',
  reason: 'In Notes',
  context: null,
  strength: 1,
});

export const NO_COUNTS: SearchCounts = { kind: [], type: [], class: [], template: [], owner: [], environment: [], archived: [] };

/** Counts as the API gives them for "payroll". */
export const COUNTS: SearchCounts = {
  kind: [
    { value: 'system', label: 'System', count: 2 },
    { value: 'component', label: 'Component', count: 2 },
    { value: 'field', label: 'Field', count: 8 },
    { value: 'knowledgeEntry', label: 'Knowledge entry', count: 2 },
    { value: 'attachment', label: 'Attachment', count: 0 },
  ],
  type: [
    { value: 'Vended', label: 'Vended', count: 8 },
    { value: 'Developed', label: 'Developed', count: 0 },
  ],
  class: [
    { value: 'A', label: 'A', count: 14 },
    { value: 'B', label: 'B', count: 0 },
  ],
  template: [{ value: VENDED_TEMPLATE, label: 'Vended System', count: 3 }],
  owner: [{ value: 'Dana Whitfield', label: 'Dana Whitfield', count: 4 }],
  environment: [
    { value: 'Development', label: 'Development', count: 3 },
    { value: 'Production', label: 'Production', count: 9 },
  ],
  archived: [
    { value: 'active', label: 'Active', count: 14 },
    { value: 'archived', label: 'Archived', count: 1 },
  ],
};

export function searchResponse(hits: SearchHit[], overrides: Partial<SearchResponse> = {}): SearchResponse {
  return { hits, total: hits.length, page: 1, pageSize: 25, counts: COUNTS, rebuilding: false, ignoredWords: 0, tookMs: 29, ...overrides };
}

export function quickResponse(overrides: Partial<QuickSearchResponse> = {}): QuickSearchResponse {
  return {
    records: [HARBOR, FEED],
    knowledge: [{ ...KB31, exact: false, reason: 'KB title' }],
    hosts: [],
    attachments: [RUNBOOK_PAGE],
    rebuilding: false,
    total: 22,
    recordsTotal: 5,
    knowledgeTotal: 1,
    attachmentsTotal: 1,
    tookMs: 12,
    ...overrides,
  };
}
