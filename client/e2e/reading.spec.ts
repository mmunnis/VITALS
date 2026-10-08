import { expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, signIn } from './support';

/** The 2a flow of sub-project 2 spec 7, on the sample data. */
test('reading: find Harbor HR by an alias, read it, reveal a secret, mark it reviewed, and keep the theme', async ({ page }) => {
  await page.clock.install();

  // 1. Sign in; the dashboard is the start page, and the rail goes to the Systems list.
  await signIn(page);
  await expect(page).toHaveURL(/\/dashboard$/);
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Systems' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Systems' })).toBeVisible();

  // 2. Filter Systems by an alias and open Harbor HR.
  await page.getByLabel('Name or alias').fill('HRIS');
  const row = page.locator('tr.rrow');
  await expect(row).toHaveCount(1);
  await expect(row.locator('.aka')).toHaveText('Also known as HRIS');
  await row.getByRole('link', { name: 'Harbor HR' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();

  // 3. Its six knowledge entries, and svc_harbor_sftp among what expires soon.
  await expect(page.locator('#sec-panel-knowledge article.kb')).toHaveCount(6);
  const watch = page.locator('.oncall__sec').filter({ hasText: 'Watch' });
  await expect(watch).toContainText('svc_harbor_sftp');
  await expect(watch).toContainText('(Payroll export feed)');

  // 4. Open the Payroll export feed, where the sample secret value is stored.
  await page.locator('#sec-panel-components').getByRole('link', { name: 'Payroll export feed' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Payroll export feed' })).toBeVisible();
  await expect(page.locator('.parent')).toContainText('Harbor HR');
  await expect(page.locator('.oncall__sec').filter({ hasText: 'Who to call' }).locator('.label')).toHaveText('Who to call · from Harbor HR');

  // 5. Reveal it, and see it hide again after 30 seconds.
  await page.getByRole('button', { name: 'Reveal value of svc_harbor_sftp' }).click();
  await expect(page.locator('.secret__val')).toHaveText(SAMPLE_SECRET);
  await expect(page.locator('.timer__txt')).toHaveText('Hides in 30 s');
  await page.clock.runFor(31_000);
  await expect(page.locator('.secret__val')).not.toHaveText(SAMPLE_SECRET);
  await expect(page.getByText(SAMPLE_SECRET)).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Reveal value of svc_harbor_sftp' })).toBeVisible();

  // 6. Mark Harbor HR reviewed.
  await page.locator('.crumbs').getByRole('link', { name: 'Harbor HR' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Harbor HR' })).toBeVisible();
  await page.getByRole('button', { name: 'Mark reviewed' }).click();
  const dialog = page.getByRole('dialog', { name: 'Mark reviewed' });
  await dialog.getByLabel('Note').fill('Checked during the end-to-end run.');
  await dialog.getByRole('button', { name: 'Mark reviewed' }).click();
  await expect(dialog).toBeHidden();
  await expect(page.locator('.plate__grid .cell').filter({ hasText: 'Last reviewed' })).toContainText('today by Administrator');
  await expect(page.getByRole('button', { name: 'Reviewed today' })).toBeDisabled();

  // 7. Switch to Dark, sign out and in, and find Dark still set.
  await chooseTheme(page, 'Dark');
  await page.getByRole('button', { name: 'Administrator, Administrator, account menu' }).click();
  await page.getByRole('menuitem', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/sign-in/);
  await expect(page.locator('html')).not.toHaveAttribute('data-theme');
  await signIn(page);
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await expect(page.getByRole('group', { name: 'Theme' }).getByRole('button', { name: 'Dark' })).toHaveAttribute('aria-pressed', 'true');
});

test('knowledge: find an entry by its number and open it on its record’s page', async ({ page }) => {
  await signIn(page, '/knowledge');
  await expect(page.getByRole('heading', { level: 1, name: 'Knowledge' })).toBeVisible();

  await page.getByLabel('Number or title').fill('31');
  await expect(page.locator('#reading')).toHaveText(/Looking for\s+KB\s*0031\s+and titles that contain “31”\./);
  await page.getByRole('link', { name: 'KB-0031 Payroll export fails with SFTP timeout' }).click();

  await expect(page).toHaveURL(/\/components\/[^#]+#kb-0031$/);
  await expect(page.locator('#kb-0031 .kb__toggle')).toBeFocused();
  await expect(page.locator('#kb-0031 .kb__toggle')).toHaveAttribute('aria-expanded', 'true');
});
