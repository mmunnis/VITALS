import { readFileSync } from 'node:fs';
import { type Page, expect, test } from '@playwright/test';
import { SAMPLE_SECRET, chooseTheme, expectAccessible, openHarbor, signIn } from './support';

/** Opens Harbor HR's "Export on-call summary" menu. */
async function openOnCallMenu(page: Page) {
  await openHarbor(page);
  await page.locator('.oncall__foot').getByRole('button', { name: 'Export on-call summary' }).click();
  const menu = page.getByRole('menu', { name: 'On-call summary' });
  await expect(menu).toBeVisible();
  // Once it has finished opening (it fades in).
  await page.locator('.xmenu').evaluate((element) => Promise.all(element.getAnimations().map((animation) => animation.finished)));
  return menu;
}

/** A PDF's document title: PDFsharp writes one with non-ASCII text as UTF-16 hex. */
function pdfTitle(pdf: string): string | null {
  const hex = /\/Title<FEFF([0-9A-F\s]+)>/.exec(pdf);
  return hex ? Buffer.from(hex[1]!.replace(/\s/g, ''), 'hex').swap16().toString('utf16le') : (/\/Title\(([^)]*)\)/.exec(pdf)?.[1] ?? null);
}

test('on-call summary: Harbor HR as one PDF page and as Markdown, from the on-call panel', async ({ page }) => {
  await signIn(page);
  const menu = await openOnCallMenu(page);
  await expect(menu.getByRole('menuitem')).toHaveText([/HTML/, /PDF/, /Word/, /Markdown/]);
  await expect(menu.getByRole('menuitem', { name: /HTML/ })).toBeFocused();

  const [pdfDownload] = await Promise.all([page.waitForEvent('download'), menu.getByRole('menuitem', { name: /PDF/ }).click()]);
  expect(pdfDownload.suggestedFilename()).toMatch(/^Harbor-HR-on-call-\d{4}-\d{2}-\d{2}\.pdf$/);
  const pdf = readFileSync((await pdfDownload.path())!).toString('latin1');
  expect(pdf.startsWith('%PDF-')).toBe(true);
  expect(pdf.match(/\/Type\s*\/Page\b/g)).toHaveLength(1);
  expect(pdfTitle(pdf)).toBe('Harbor HR · On-call summary');
  expect(pdf).toContain('/URI(https://harbor.riverton.example/)');
  expect(pdf).not.toContain(SAMPLE_SECRET);
  await expect(page.getByRole('menu', { name: 'On-call summary' })).toBeHidden();
  await expect(page.locator('.oncall__foot').getByRole('button', { name: 'Export on-call summary' })).toBeFocused();
  await expect(page.locator('.toast').filter({ hasText: pdfDownload.suggestedFilename() })).toBeVisible();

  const markdownMenu = await openOnCallMenu(page);
  const [markdown] = await Promise.all([page.waitForEvent('download'), markdownMenu.getByRole('menuitem', { name: /Markdown/ }).click()]);
  expect(markdown.suggestedFilename()).toMatch(/^Harbor-HR-on-call-\d{4}-\d{2}-\d{2}\.md$/);
  const text = readFileSync((await markdown.path())!, 'utf8');
  expect(text).toContain('# Harbor HR\n\n**On call · System** · Class A');
  expect(text).toContain('1. **Dana Whitfield** · System owner · Internal · `x4412`');
  expect(text).toContain('- **KB-0031 Payroll export fails with SFTP timeout** · Payroll export feed');
  expect(text).not.toContain(SAMPLE_SECRET);
});

for (const theme of ['Light', 'Dark'] as const) {
  test(`the on-call menu meets WCAG 2.2 A and AA in ${theme}`, async ({ page }) => {
    await signIn(page);
    await chooseTheme(page, theme);
    await openOnCallMenu(page);

    await expectAccessible(page);
  });
}
