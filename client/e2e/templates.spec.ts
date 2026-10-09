import { type Browser, type Page, expect, test } from '@playwright/test';
import { api, chooseTheme, expectAccessible, signIn, words } from './support';

/** Sam Whitaker, another Administrator, who publishes a version while a draft is open. */
const SAM = { userName: 'swhitaker', displayName: 'Sam Whitaker', password: 'Sam-Whitaker-Admin-1' };

interface Definition {
  readonly sections: readonly { key: string; title: string; order: number }[];
  readonly fields: readonly { key: string; section: string; label: string; type: string; settings: object | null; help: string | null; required: boolean; order: number; pinned: boolean }[];
}

interface Editor {
  readonly template: { readonly id: string; readonly currentVersion: number };
  readonly draft: { readonly concurrencyStamp: string } | null;
  readonly base: Definition | null;
}

/** Waits until the draft has saved itself (the save bar says when). */
async function saved(page: Page): Promise<void> {
  await expect(page.locator('app-draft-bar .draftst__t')).toContainText(/saved/);
}

/** Adds a field of a type to a section with the Add field dialog, and waits for its settings. */
async function addField(page: Page, section: string, type: string, label: string): Promise<void> {
  await page.getByRole('button', { name: `Add field to ${section}` }).click();
  const dialog = page.getByRole('dialog', { name: `Add field to ${section}` });
  await dialog.locator('.type').filter({ has: page.locator('.type__name', { hasText: new RegExp(`^${type}$`) }) }).click();
  await dialog.getByLabel(/^Label/).fill(label);
}

/** Waits for a toast to finish appearing, so axe sees its colours as they are. */
async function toast(page: Page, text: string): Promise<void> {
  const shown = page.locator('.toast').filter({ hasText: text });
  await expect(shown).toBeVisible();
  await shown.evaluate((el) => Promise.all(el.getAnimations({ subtree: true }).map((animation) => animation.finished)));
}

/** Signs Sam in on a browser of his own. */
async function samSignsIn(browser: Browser): Promise<Page> {
  const page = await (await browser.newContext()).newPage();
  await page.goto('/sign-in');
  await page.getByLabel('User name').fill(SAM.userName);
  await page.getByLabel('Password', { exact: true }).fill(SAM.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).not.toHaveURL(/\/sign-in/);
  return page;
}

test('templates: an Administrator creates a template, adds a section and fields, publishes it, a system is made with it, and version 2 offers that system the update', async ({ page }) => {
  await signIn(page, '/admin/templates');

  // 1. New template: a draft, with the core fields, that nobody can choose yet.
  await expect(page.getByRole('heading', { level: 1, name: 'Templates' })).toBeVisible();
  await page.getByRole('button', { name: 'New template' }).first().click();
  const create = page.getByRole('dialog', { name: 'New template' });
  await create.getByLabel(/^Name/).fill('Cloud Service');
  await create.getByRole('button', { name: 'Create draft' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Cloud Service' })).toBeVisible();
  await expect(page.locator('app-template-head')).toContainText('Not published yet: nobody can choose it until you publish version 1');

  // 2. A section of its own, then a text field, a table and a link that allows two link types.
  await page.getByRole('button', { name: 'Add section' }).click();
  await page.locator('app-template-section').last().locator('input').fill('Operations');
  await page.keyboard.press('Enter');
  await addField(page, 'Operations', 'Text', 'Maintenance window');
  await expect(page.getByRole('dialog', { name: 'Add field to Operations' }).getByLabel('Key')).toHaveValue('maintenanceWindow');
  await page.getByRole('dialog', { name: 'Add field to Operations' }).getByRole('button', { name: 'Add field' }).click();
  await expect(page.locator('#fp-title')).toHaveText('Maintenance window');

  await addField(page, 'Operations', 'Table', 'License entitlements');
  const table = page.getByRole('dialog', { name: 'Add field to Operations' });
  await table.getByLabel('Column 1, label').fill('Module');
  await table.getByRole('button', { name: 'Add column' }).click();
  await table.getByLabel('Column 2, label').fill('Seats');
  await table.getByLabel('Column 2, type').selectOption('number');
  await table.getByRole('button', { name: 'Add field' }).click();
  await expect(page.locator('#fp-title')).toHaveText('License entitlements');

  await addField(page, 'Operations', 'Link to a system', 'Sign-in provider');
  await page.getByRole('dialog', { name: 'Add field to Operations' }).getByRole('button', { name: 'Add field' }).click();
  const panel = page.locator('app-field-panel');
  await panel.getByRole('checkbox', { name: /^Replaced by/ }).uncheck();
  await panel.getByRole('checkbox', { name: /^Integrates with/ }).uncheck();
  await expect(panel.getByRole('checkbox', { name: /^Depends on/ })).toBeChecked();
  await saved(page);
  await expect(page.locator('#sec-operations, app-template-section').last()).toContainText(words('Sign-in provider Link to a system'));

  // 3. The keyboard moves along the views; Preview draws the edit page from the draft.
  await page.locator('#tab-fields').focus();
  await page.keyboard.press('ArrowRight');
  await expect(page.locator('#tab-preview')).toHaveAttribute('aria-selected', 'true');
  await expect(page.locator('app-template-preview .pframe__strip h2')).toHaveText('Preview · the edit page of a new Cloud Service');
  await expect(page.locator('app-template-preview')).toContainText('Maintenance window');
  await page.keyboard.press('ArrowLeft');
  await expect(page.locator('#tab-fields')).toHaveAttribute('aria-selected', 'true');

  // 4. Review and publish version 1.
  await page.getByRole('button', { name: 'Review and publish v1' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Review and publish' })).toBeVisible();
  await expect(page.locator('app-change-table').first()).toContainText('Fields in version 1');
  await expect(page.locator('app-change-table').first()).toContainText(words('Sign-in provider LINK Operations · Depends on'));
  await page.getByRole('button', { name: 'Publish version 1' }).click();
  await expect(page.locator('#published-n')).toContainText('Version 1 of Cloud Service is published');
  await expect(page.locator('#tab-records')).toHaveAttribute('aria-selected', 'true');
  const id = /\/admin\/templates\/([^/?]+)/.exec(page.url())![1]!;

  // 5. A system made with it: the link offers only the link type the field allows.
  await page.goto('/systems');
  await page.getByRole('button', { name: 'New system' }).click();
  const dialog = page.getByRole('dialog', { name: 'New system' });
  await dialog.locator('.tplcard').filter({ hasText: 'Cloud Service' }).click();
  await dialog.getByRole('textbox', { name: /^Name/ }).fill('Billing Gateway');
  await dialog.getByLabel('Class B, reviewed every 180 days').check();
  await dialog.getByRole('radio', { name: 'Vended', exact: true }).check();
  await dialog.getByRole('button', { name: 'Create system' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+\/edit$/);
  await expect(page.getByLabel('Link type for Sign-in provider').locator('option')).toHaveText(['No link type', 'Depends on']);
  await page.getByRole('textbox', { name: 'Maintenance window' }).fill('Sundays 02:00–04:00');
  await page.getByRole('button', { name: 'Save changes' }).click();
  await expect(page).toHaveURL(/\/systems\/[^/]+$/);
  const system = /\/systems\/([^/?]+)/.exec(page.url())![1]!;

  // 6. Version 2: a label changed and a field added; the review says what Billing Gateway gets.
  await page.goto(`/admin/templates/${id}`);
  await page.getByRole('button', { name: 'Edit template' }).click();
  await saved(page);
  await page.locator('[data-id="f:maintenanceWindow"] .frow__btn').click();
  await panel.getByLabel(/^Label/).fill('Maintenance hours');
  await addField(page, 'Operations', 'Text', 'Data classification');
  await page.getByRole('dialog', { name: 'Add field to Operations' }).getByRole('button', { name: 'Add field' }).click();
  await saved(page);
  await page.getByRole('button', { name: 'Review and publish', exact: true }).click();
  await expect(page.locator('.ecn__grid')).toContainText(words('Fields added 1'));
  await expect(page.locator('.ecn__grid')).toContainText(words('Fields changed 1 1 renamed'));
  await expect(page.locator('.ecn__grid')).toContainText(words('Systems offered it 1 1 on v1'));
  await expect(page.locator('app-change-table').filter({ hasText: 'Fields changed' })).toContainText(words('Values stay, under the new label'));
  await page.getByRole('button', { name: 'Publish version 2' }).click();

  // 7. Billing Gateway is behind, and its update is a link away.
  await expect(page.locator('#published-n')).toContainText('Version 2 of Cloud Service is published');
  const row = page.locator('app-template-records tbody tr').filter({ hasText: 'Billing Gateway' });
  await expect(row).toContainText(words('v1 1 behind'));
  await row.getByRole('link', { name: 'Review update on Billing Gateway' }).click();
  await expect(page).toHaveURL(new RegExp(`/systems/${system}/template-update$`));
  await expect(page.getByRole('heading', { level: 1, name: 'Review template update' })).toBeVisible();
  await expect(page.locator('app-template-update-page')).toContainText(words('Data classification TEXT Operations Starts empty'));
  await expect(page.locator('app-template-update-page')).toContainText(words('Label Maintenance window Maintenance hours'));
});

test('templates: someone else publishes while a draft is open; their version is brought into the draft, which publishes after it (axe in light and dark)', async ({ page, browser }) => {
  await signIn(page, '/admin/templates');

  // 1. A published template, Courier Service, and Sam's account.
  const made = await api(page, 'POST', '/templates/drafts', { name: 'Courier Service', appliesTo: 'system' });
  expect(made.status).toBe(201);
  const first = made.json as Editor;
  const id = first.template.id;
  const draft = (await api(page, 'GET', `/templates/${id}/draft`)).json as Editor & { draft: Definition & { concurrencyStamp: string } };
  const fields = [...draft.draft.fields, { key: 'trackingUrl', section: 'certificatesAndSecrets', label: 'Tracking site', type: 'url', settings: null, help: null, required: false, order: 30, pinned: false }];
  const put = await api(page, 'PUT', `/templates/${id}/draft`, { concurrencyStamp: draft.draft.concurrencyStamp, sections: draft.draft.sections, fields });
  expect(put.status).toBe(200);
  const stamp = ((put.json as Editor).draft as { concurrencyStamp: string }).concurrencyStamp;
  expect((await api(page, 'POST', `/templates/${id}/draft/publish`, { concurrencyStamp: stamp })).status).toBe(200);
  expect((await api(page, 'POST', '/users', { userName: SAM.userName, displayName: SAM.displayName, password: SAM.password, roles: ['Administrator'] })).status).toBe(201);

  // 2. Our draft of version 2: Tracking site renamed.
  await page.goto(`/admin/templates/${id}`);
  await page.getByRole('button', { name: 'Edit template' }).click();
  await saved(page);
  await page.locator('[data-id="f:trackingUrl"] .frow__btn').click();
  await page.locator('app-field-panel').getByLabel(/^Label/).fill('Tracking page');
  await saved(page);

  // 3. Meanwhile Sam publishes version 2 through the API: a field added, and Tracking site's help.
  const sam = await samSignsIn(browser);
  const current = (await api(sam, 'GET', `/templates/${id}`)).json as Definition & { currentVersion: number };
  const theirs = current.fields.map((f) => (f.key === 'trackingUrl' ? { ...f, help: 'Where customers follow a delivery.' } : f));
  const published = await api(sam, 'PUT', `/templates/${id}`, {
    expectedVersion: current.currentVersion,
    sections: current.sections,
    fields: [...theirs, { key: 'carrier', section: 'overview', label: 'Carrier', type: 'text', settings: null, help: null, required: false, order: 30, pinned: false }],
  });
  expect(published.status).toBe(200);
  await sam.context().close();

  // 4. The review says so, shows what Sam changed, and holds Publish back.
  await page.getByRole('button', { name: 'Review and publish', exact: true }).click();
  const conflict = page.locator('#conflict-n');
  await expect(conflict).toContainText(/Sam Whitaker published version 2 at \d\d:\d\d, after you started this draft/);
  const samTable = page.locator('app-change-table').filter({ hasText: 'What Sam’s version 2 changed' });
  await expect(samTable).toContainText(words('Carrier TXT Overview Not in your draft'));
  await expect(samTable).toContainText(words('Both kept You changed its label and Sam its help text.'));
  await expect(page.locator('.savebar__status')).toContainText('Bring version 2 into the draft first.');
  await expectAccessible(page);
  await chooseTheme(page, 'Dark');
  await expectAccessible(page);
  await chooseTheme(page, 'Light');

  // 5. Bring version 2 in: the draft keeps its own change, takes Sam's, and publishes as version 3.
  await conflict.getByRole('button', { name: 'Bring version 2 into my draft' }).click();
  await expect(page.locator('#rebased-n')).toContainText('Your draft now includes Sam’s version 2');
  await expect(page.locator('#rebased-n')).toBeFocused();
  await toast(page, 'Version 2 brought into your draft. It publishes as version 3.');
  await expect(page.locator('#conflict-n')).toHaveCount(0);
  await expect(page.locator('app-change-table').filter({ hasText: 'Fields changed' })).toContainText(words('Label Tracking site Tracking page'));
  await expectAccessible(page);

  // 6. Publish with the keyboard.
  await page.getByRole('button', { name: 'Publish version 3' }).focus();
  await page.keyboard.press('Enter');
  await expect(page.locator('#published-n')).toContainText('Version 3 of Courier Service is published');
  await expect(page.locator('#published-n')).toBeFocused();
  const editor = (await api(page, 'GET', `/templates/${id}/draft`)).json as Editor & { base: Definition };
  expect(editor.template.currentVersion).toBe(3);
  expect(editor.base.fields.find((f) => f.key === 'trackingUrl')).toMatchObject({ label: 'Tracking page', help: 'Where customers follow a delivery.' });
  expect(editor.base.fields.some((f) => f.key === 'carrier')).toBe(true);
  await expectAccessible(page);
  await chooseTheme(page, 'Dark');
  await expectAccessible(page);
  await chooseTheme(page, 'System');
});
