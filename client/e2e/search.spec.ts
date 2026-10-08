import { type Page, expect, test } from '@playwright/test';
import { openSystem, signIn } from './support';

/**
 * Search (sub-project 4 spec 4b and section 9): the guide's searches on the sample data (Harbor HR by its alias, a typo,
 * a host name, whole or by its short name, a KB number, the text inside an attached file), what a hit says (how long the
 * search took, how many terms matched, a file's size, a host's environment and address, what a DNS alias points at),
 * the Sort menu and filters kept in the URL, the top bar's quick results by keyboard, and on a phone the search sheet,
 * a modal dialog.
 */

/** The Search page for a query, once its results (or its "nothing matches") are there. */
async function searchFor(page: Page, q: string, more = ''): Promise<void> {
  await page.goto(`/search?q=${encodeURIComponent(q)}${more}`);
  await expect(page.locator('.hits > li, .nores').first()).toBeVisible();
}

const results = (page: Page) => page.locator('.hits > li');

/** A word of this run's own (letters only, so no earlier run's word is a close spelling of it). */
function unique(start: string): string {
  return `${start}${Array.from({ length: 10 }, () => String.fromCharCode(97 + Math.floor(Math.random() * 26))).join('')}`;
}

/** Adds a text file to a system's attachments, as a person would. */
async function attach(page: Page, system: string, name: string, text: string): Promise<void> {
  await openSystem(page, system);
  await page.locator('#sec-panel-attachments .bay input[type=file]').setInputFiles([{ name, mimeType: 'text/plain', buffer: Buffer.from(text) }]);
  await expect(page.getByText(`Added ${name} to ${system}.`)).toBeVisible();
}

test('search: Harbor HR by its alias, by a typo, a server by its host name and an entry by its number', async ({ page }) => {
  await signIn(page);

  // 1. An alias: Harbor HR first, and why; how long the search took.
  await searchFor(page, 'hris');
  await expect(results(page).first().locator('.result__title')).toHaveText('Harbor HR');
  await expect(results(page).first().locator('.why')).toHaveText('Alias');
  await expect(results(page).first().locator('.result__snip')).toContainText('Also known as HRIS');
  await expect(page.locator('.qbar__meta .end > .mono')).toHaveText(/^\d+ results? · \d+ ms$/);

  // 2. A typo: Harbor HR still first, its matches drawn as close spellings, and an exact search offered.
  await searchFor(page, 'harbr');
  await expect(results(page).first().locator('.result__title')).toHaveText('Harbor HR');
  await expect(page.locator('.qbar__said')).toContainText('No exact match for harbr. Showing close spellings: harbor.');
  await expect(results(page).first().locator('.why')).toHaveClass(/why--close/);

  // 3. A host name, whole: the servers that have it, exactly, first, with their environment and address.
  await searchFor(page, 'hrsql-p01.corp.riverton.example');
  await expect(page.locator('.qbar__said')).toHaveText('hrsql-p01.corp.riverton.example is a host name, so exact matches come first.');
  await expect(results(page).first().locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(results(page).first().locator('.ktag')).toHaveText('Server');
  await expect(results(page).first().locator('.result__snip')).toHaveText(/^Server in Harbor HR.* · Production · 10\.20\.6\.30$/);

  // 4. Its short name is exact too (spec 4 section 9).
  await searchFor(page, 'hrsql-p01');
  await expect(page.locator('.qbar__said')).toHaveText('hrsql-p01 is a host name, so exact matches come first.');
  await expect(results(page).first().locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(results(page).first().locator('.result__title')).toHaveText('hrsql-p01.corp.riverton.example');
  await expect(results(page).first().locator('.result__title mark')).toHaveText('hrsql-p01');
  await expect(results(page).first().locator('.result__why')).toContainText('Listed first');

  // 5. A DNS alias by its short name: the alias, and the server it points at.
  await searchFor(page, 'hrsql-p02');
  await expect(results(page).first().locator('.ktag')).toHaveText('DNS alias');
  await expect(results(page).first().locator('.result__title')).toHaveText('hrsql-p02.corp.riverton.example');
  await expect(results(page).first().locator('.result__snip')).toHaveText('DNS alias of sqlclus01-n1.corp.riverton.example, a server in SQLCLUS01 · Production');

  // 6. A KB number, as people type it: the entry first, and it opens on its record's page.
  await searchFor(page, 'kb31');
  await expect(page.locator('.qbar__said')).toHaveText('kb31 is a knowledge entry number, so KB-0031 comes first.');
  const entry = results(page).first();
  await expect(entry.locator('.result__title')).toHaveText('Payroll export fails with SFTP timeout, KB-0031');
  await entry.getByRole('link').click();
  await expect(page).toHaveURL(/\/components\/[0-9a-f-]+#kb-0031$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
});

test('search: how many terms a hit matched, and what a file found by its name is', async ({ page }) => {
  await signIn(page);

  await searchFor(page, 'sftp timeout');
  await expect(results(page).first().locator('.result__title')).toHaveText('Payroll export fails with SFTP timeout, KB-0031');
  await expect(results(page).first().locator('.result__why')).toContainText('Both terms');

  await searchFor(page, 'harbor-architecture');
  const file = results(page).first();
  await expect(file.locator('.result__title')).toHaveText('harbor-architecture.png');
  await expect(file.locator('.why')).toHaveText('File name');
  await expect(file.locator('.result__snip')).toHaveText(/^PNG image · \d+ KB\. Pictures are found by their file name only\.$/);
});

test('search: the words inside an attached file, with the page they are on', async ({ page }) => {
  const word = unique('zephyr');
  await signIn(page);
  await attach(page, 'Permit Portal', 'permit-cutover-notes.txt', `Inspection queue cutover: move the ${word} scheduler to the new host on Friday.`);

  // Each server's index follows the change feed within a second or two.
  await expect(async () => {
    await searchFor(page, word);
    await expect(results(page).first().locator('.result__title')).toHaveText('permit-cutover-notes.txt', { timeout: 1_000 });
  }).toPass({ timeout: 30_000 });
  const hit = results(page).first();
  await expect(hit.locator('.result__kind')).toHaveText(/Attachment\s*Page\s*1/);
  await expect(hit.locator('.result__title')).toHaveText('permit-cutover-notes.txt');
  await expect(hit.locator('.result__snip mark')).toHaveText(word);
  await expect(hit.locator('.why')).toHaveText('In permit-cutover-notes.txt');
  await expect(hit.getByRole('link')).toHaveAttribute('href', /\/systems\/[0-9a-f-]+#sec-panel-attachments$/);
});

test('search: the Sort menu puts the newest first or orders by system name, and the URL keeps it', async ({ page }) => {
  const word = unique('quasar');
  const name = `keystone-payroll-${word}.txt`;
  await signIn(page);
  await attach(page, 'Keystone Access', name, `Payroll badge export notes, ${word}.`);
  await searchFor(page, 'payroll');
  const sort = page.getByRole('combobox', { name: 'Sort results' });
  await expect(sort).toHaveValue('best');

  // Newest first: the file just added comes first (once the index has it).
  await sort.selectOption('newest');
  await expect(page).toHaveURL(/[?&]sort=newest(&|$)/);
  await expect(page.locator('.sfoot > span')).toHaveText('Newest first');
  await expect(async () => {
    await page.reload();
    await expect(results(page).first().locator('.result__title')).toHaveText(name, { timeout: 1_000 });
  }).toPass({ timeout: 30_000 });
  await expect(sort).toHaveValue('newest');

  // By system name: the order the API gives for it, its systems' names in order.
  await sort.selectOption('system');
  await expect(page).toHaveURL(/[?&]sort=system(&|$)/);
  await expect(page.locator('.sfoot > span')).toHaveText('By system name, best match first within each');
  const api = (await (await page.request.get('/api/v1/search?q=payroll&sort=system&pageSize=25')).json()) as { hits: { record: { id: string; systemName: string } }[] };
  const systems = api.hits.map((hit) => hit.record.systemName);
  expect(systems).toEqual([...systems].sort((a, b) => a.localeCompare(b, 'en', { sensitivity: 'base' })));
  await expect(results(page)).toHaveCount(api.hits.length);
  await expect(results(page).first().getByRole('link')).toHaveAttribute('href', new RegExp(`/${api.hits[0]!.record.id}(#|$)`));

  // Best match again: the URL says nothing of the sort.
  await sort.selectOption('best');
  await expect(page).toHaveURL(/\/search\?q=payroll$/);
});

test('search: filters with counts narrow the results, stay in the URL, and archived records come when asked for', async ({ page }) => {
  await signIn(page);
  await searchFor(page, 'payroll');
  const kind = page.locator('.fgroup').filter({ has: page.locator('legend', { hasText: /^Kind$/ }) });
  const entries = kind.locator('.fopt').filter({ hasText: 'Knowledge entry' });
  const count = Number(await entries.locator('.n').textContent());
  expect(count).toBeGreaterThan(0);

  await entries.getByRole('checkbox').check();
  await expect(page).toHaveURL(/[?&]kind=knowledgeEntry(&|$)/);
  await expect(results(page)).toHaveCount(count);
  await expect(results(page).locator('.ktag')).toHaveText(Array(count).fill('Knowledge entry'));
  await expect(page.locator('.search-main > .applied')).toContainText('Filtered by');

  // The URL is the search: a reload shows the same.
  await page.reload();
  await expect(results(page)).toHaveCount(count);
  await expect(entries.getByRole('checkbox')).toBeChecked();

  // A chip takes its filter off again.
  await page.locator('.search-main > .applied').getByRole('button', { name: 'Remove filter Kind: Knowledge entry' }).click();
  await expect(page).not.toHaveURL(/kind=/);
  await expect(page.locator('.search-main > .applied')).toHaveCount(0);

  // An archived system is found only when asked for.
  await searchFor(page, 'peopletrack');
  await expect(page.locator('.nores h3')).toHaveText('Nothing matches “peopletrack”');
  await page.getByRole('button', { name: 'Show archived results' }).click();
  await expect(page).toHaveURL(/archived=true/);
  await expect(results(page).first().locator('.result__title')).toHaveText('PeopleTrack');
  await expect(results(page).first()).toHaveClass(/is-archived/);
  await expect(page.getByRole('switch', { name: /Include archived/ })).toHaveAttribute('aria-checked', 'true');
});

test('search: the top bar’s quick results, by keyboard', async ({ page }) => {
  await signIn(page, '/systems');
  await expect(page.locator('tr.rrow').first()).toBeVisible();
  const box = page.getByRole('combobox', { name: 'Search VITALS' });

  // "/" from the page puts the focus in the box; after 2 characters the results come, grouped.
  await page.keyboard.press('/');
  await expect(box).toBeFocused();
  await page.keyboard.type('harb');
  const list = page.getByRole('listbox', { name: 'Quick results for harb' });
  await expect(list).toBeVisible();
  await expect(box).toHaveAttribute('aria-expanded', 'true');
  await expect(list.locator('.ogroup__k').first()).toContainText('Systems and components');
  await expect(list.getByRole('option').last()).toHaveText(/See all \d+ results for “harb”/);

  // The arrows move through the rows; Enter opens the one selected.
  await page.keyboard.press('ArrowDown');
  const first = list.getByRole('option').first();
  await expect(box).toHaveAttribute('aria-activedescendant', (await first.getAttribute('id'))!);
  await expect(first).toHaveAttribute('aria-selected', 'true');
  await expect(first).toContainText('Harbor HR');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
  await expect(list).toBeHidden();

  // Ctrl K comes back to it; Escape closes the list, then clears the box.
  await page.keyboard.press('Control+k');
  await expect(box).toBeFocused();
  await box.fill('payroll');
  await expect(page.getByRole('listbox', { name: 'Quick results for payroll' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('listbox')).toHaveCount(0);
  await expect(box).toHaveValue('payroll');

  // Enter with nothing selected opens the Search page for it.
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/search\?q=payroll$/);
  await expect(results(page).first()).toBeVisible();
  await expect(page.getByRole('link', { name: 'Search', exact: true })).toHaveAttribute('aria-current', 'page');

  // While typing in a field, "/" is typed.
  const query = page.locator('#q');
  await query.click();
  await page.keyboard.press('End');
  await page.keyboard.type('/x');
  await expect(query).toHaveValue('payroll/x');
  await expect(box).not.toBeFocused();
});

test('search: the quick results find a server by its short name exactly, and date their knowledge entries', async ({ page }) => {
  await signIn(page, '/systems');
  const box = page.getByRole('combobox', { name: 'Search VITALS' });

  // A server's short name: the hosts come first, the whole name exact, with its environment.
  await box.fill('hrsql-p01');
  const hosts = page.getByRole('listbox', { name: 'Quick results for hrsql-p01' });
  await expect(hosts.locator('.ogroup__k').first()).toContainText('Hosts');
  const server = hosts.getByRole('option').first();
  await expect(server.locator('.opt__host')).toHaveText('hrsql-p01.corp.riverton.example');
  await expect(server.locator('.why')).toHaveText(/Exact\s*Host name/);
  await expect(server.locator('.opt__sub')).toHaveText(/^Server in Harbor HR.* · Production$/);

  // A knowledge entry found by its title says where it is and when it was written.
  await box.fill('sftp timeout');
  const entries = page.getByRole('listbox', { name: 'Quick results for sftp timeout' });
  const entry = entries.locator('.ogroup').filter({ hasText: 'Knowledge entries' }).getByRole('option').first();
  await expect(entry.locator('.opt__sub')).toHaveText(/^Harbor HR › Payroll export feed · [A-Z][a-z]{2} \d{1,2}, \d{4}$/);
});

test('search: on a phone the box opens the search sheet, a modal dialog that Escape and Cancel close', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page, '/systems');
  const box = page.locator('#gq');
  await expect(box).toHaveAttribute('placeholder', 'Search');

  await box.click();
  const sheet = page.getByRole('dialog', { name: 'Search VITALS' });
  await expect(sheet).toBeVisible();
  expect(await sheet.evaluate((dialog) => dialog.matches(':modal'))).toBe(true);
  const own = sheet.getByRole('combobox', { name: 'Search VITALS' });
  await expect(own).toBeFocused();
  await expect(sheet.locator('.qr__tips')).toContainText('Type at least 2 characters.');

  await own.fill('hrsql');
  const list = sheet.getByRole('listbox', { name: 'Quick results for hrsql' });
  await expect(list).toBeVisible();
  await expect(own).toHaveAttribute('aria-expanded', 'true');

  // The page behind can't be reached: Tab and Shift Tab go round the sheet's box and Cancel.
  for (const key of ['Tab', 'Tab', 'Tab', 'Shift+Tab', 'Shift+Tab']) {
    await page.keyboard.press(key);
    expect(await page.evaluate(() => document.activeElement?.closest('dialog.gsheet') !== null)).toBe(true);
  }

  // Escape closes it, and the focus goes back to the top bar's box, with what was typed.
  await own.focus();
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  await expect(box).toBeFocused();
  await expect(box).toHaveValue('hrsql');

  // A tap opens it again, with the results; Cancel closes it.
  await box.click();
  await expect(sheet).toBeVisible();
  await expect(list).toBeVisible();
  await sheet.getByRole('button', { name: 'Cancel' }).click();
  await expect(sheet).toBeHidden();
});
