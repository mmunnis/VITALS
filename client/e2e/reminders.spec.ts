import { type Page, expect, test } from '@playwright/test';
import { type SmtpSink, startSmtpSink } from './smtp-sink';
import { APP_POLICY, api, chooseTheme, expectAccessible, setEmail, signIn } from './support';

/** The Administrator's own address for the test email (Marcus Lee, as in the samples). */
const MARCUS = 'marcus.lee@riverton.example';

/** The Applications Team's address: the sink refuses it, as a relay refuses a mailbox it doesn't know. */
const APPS = 'apps@riverton.example';

/** Everyone the sample data's reminders go to: owners and internal support contacts with an email. */
const RECIPIENTS = [
  'ana.okafor@riverton.example',
  'apps@riverton.example',
  'dana.whitfield@riverton.example',
  'dba@riverton.example',
  'hris@riverton.example',
  'jordan.castillo@riverton.example',
  'nadia.kerr@riverton.example',
  'priya.raman@riverton.example',
  'servers@riverton.example',
];

interface Settings {
  enabled: boolean;
  smtp: { host: string | null; port: number; security: string; userName: string | null };
  senderName: string;
  senderAddress: string | null;
  runAt: string;
  windows: number[];
  overdueRepeatDays: number;
  version: number;
  status: { lastRun: { state: string } | null };
}

/** Sets the public address, a general setting: every link in a reminder starts with it. */
async function setPublicAddress(page: Page, address: string | null): Promise<void> {
  const settings = (await api(page, 'GET', '/settings')).json as { defaultReviewCycleDays: number; expiryReminderWindows: number[]; organizationName: string | null; version: number };
  const saved = await api(page, 'PUT', '/settings', {
    defaultReviewCycleDays: settings.defaultReviewCycleDays,
    expiryReminderWindows: settings.expiryReminderWindows,
    organizationName: settings.organizationName,
    publicAddress: address,
    expectedVersion: settings.version,
  });
  expect(saved.status).toBe(200);
}

/** The digests the sink was given (the test email isn't one). */
function digests(sink: SmtpSink) {
  return sink.messages.filter((m) => /^Subject: VITALS: /m.test(m.data));
}

/** A message's plain-text part, as sent. */
function plainText(data: string): string {
  const start = data.indexOf('Content-Type: text/plain');
  return data.slice(start, data.indexOf('Content-Type: text/html', start));
}

/**
 * Puts the shared sample data and the account back, whatever happened: reminders off (the relay the test used left in
 * place, harmless with them off), no public address, no email, the theme back to System. Acknowledgements stay, as they would.
 */
async function putBack(page: Page): Promise<void> {
  await page.goto('about:blank');
  const settings = (await api(page, 'GET', '/settings/reminders')).json as Settings;
  const off = await api(page, 'PUT', '/settings/reminders', {
    enabled: false,
    smtp: { ...settings.smtp, password: null },
    senderName: settings.senderName,
    senderAddress: settings.senderAddress,
    runAt: settings.runAt,
    windows: settings.windows,
    overdueRepeatDays: settings.overdueRepeatDays,
    expectedVersion: settings.version,
  });
  expect(off.status).toBe(200);
  await setPublicAddress(page, null);
  await setEmail(page, null);
  const preferences = (await api(page, 'GET', '/me/preferences')).json as Record<string, unknown>;
  expect((await api(page, 'PUT', '/me/preferences', { ...preferences, theme: 'system' })).status).toBe(200);
}

test('reminders: an Administrator sets up the relay and tests it, the run emails each person once, the log, and acknowledging from the dashboard and from an email', async ({ page }) => {
  // The run comes at the job's next look (once a minute), so this test may wait that long.
  test.setTimeout(240_000);
  const sink = await startSmtpSink();
  sink.refused.add(APPS);
  try {
    await signIn(page);
    await setEmail(page, MARCUS);
    const origin = new URL(page.url()).origin;
    await setPublicAddress(page, origin);

    // 1. The Administration area leads to the Reminder settings, off as installed.
    await page.goto('/dashboard');
    await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Admin' }).click();
    await page.getByRole('link', { name: 'Reminder settings' }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Reminder settings' })).toBeVisible();
    await expect(page.getByRole('switch', { name: 'Send reminder emails' })).toHaveAttribute('aria-checked', 'false');
    await expect(page.locator('app-reminder-status h2')).toHaveText('Reminders are off');

    // 2. The relay (the test's sink: plain text, no sign-in), the sender and the address; a test email goes to Marcus.
    await page.locator('#host').fill('127.0.0.1');
    await page.locator('#port').fill(String(sink.port));
    await page.getByRole('radio', { name: /^None/ }).check();
    await page.locator('#faddr').fill('vitals@riverton.example');
    await page.locator('#runat').fill('00:00');
    await page.getByRole('button', { name: 'Send a test email' }).click();
    await expect(page.locator('.testres.is-ok')).toContainText(`Test email sent to ${MARCUS}`);
    expect(sink.messages.map((m) => [m.to.join(), /^Subject: (.*)$/m.exec(m.data)?.[1]])).toEqual([[MARCUS, 'VITALS test email']]);
    await expectAccessible(page);

    // 3. Turned on and saved: the run whose time has passed today goes at the job's next look.
    await page.getByRole('switch', { name: 'Send reminder emails' }).click();
    await expect(page.locator('.savebar__status')).toHaveText('Unsaved changes');
    await page.getByRole('button', { name: 'Save settings' }).click();
    await expect(page.getByRole('heading', { name: 'Reminder settings saved.' })).toBeFocused();
    await expect(page.locator('app-reminder-status h2')).toHaveText('Reminders are on');
    await expect.poll(async () => ((await api(page, 'GET', '/settings/reminders')).json as Settings).status.lastRun?.state ?? 'none', { timeout: 150_000, intervals: [2_000] }).toBe('finished');

    // 4. One digest a person, owners and internal contacts only; Dana's names Harbor HR and links to VITALS.
    const sent = digests(sink);
    expect(sent.map((m) => m.to.join()).sort()).toEqual(RECIPIENTS.filter((r) => r !== APPS));
    const dana = sent.find((m) => m.to.includes('dana.whitfield@riverton.example'))!;
    expect(dana.data).toMatch(/^Subject: VITALS: (1 thing needs|\d+ things need) attention on Harbor HR$/m);
    expect(plainText(dana.data)).toContain('Hello Dana,');
    expect(plainText(dana.data)).toContain(`Acknowledge: ${origin}/components/`);
    expect(dana.data).toContain('Content-Type: text/html');

    // 5. The log: every digest, the refused one tried again at the next run; narrowed to what wasn't delivered.
    await page.reload();
    await page.getByRole('link', { name: 'Reminders log', exact: true }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'Reminders log' })).toBeVisible();
    await expect(page.locator('.reg__status [role="status"]')).toHaveText(`${RECIPIENTS.length} entries · last 7 days`);
    await expect(page.locator('.logtbl .grp th')).toContainText(`${RECIPIENTS.length} digests · 1 not delivered`);
    await page.locator('#f-state').selectOption('notDelivered');
    await expect(page.locator('.reg__status [role="status"]')).toHaveText('1 entry · last 7 days');
    const refused = page.locator('.logtbl tbody tr:not(.grp)');
    await expect(refused.locator('.addr-chip')).toHaveText(APPS);
    await expect(refused.locator('.col-state')).toContainText('Will retry');
    await expect(refused).toContainText('no such mailbox');
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
    }

    // 6. The dashboard: Payroll export feed's secret acknowledged with a note, which shows under its row.
    await page.goto('/dashboard');
    await page.getByRole('button', { name: 'Acknowledge svc_harbor_sftp' }).click();
    const dialog = page.getByRole('dialog', { name: 'Acknowledge reminder' });
    await expect(dialog).toBeVisible();
    await expectAccessible(page);
    await dialog.getByLabel('What was done').fill('Rotation booked with the bank for Monday.');
    await dialog.getByRole('button', { name: 'Acknowledge' }).click();
    await expect(dialog).toBeHidden();
    await expect(page.locator('.ack__note').filter({ hasText: 'Rotation booked with the bank for Monday.' })).toBeVisible();

    // 7. Ana's email link: it signs in as usual (here, already signed in), opens the record with the dialog open.
    const ana = sent.find((m) => m.to.includes('ana.okafor@riverton.example'))!;
    const link = /Acknowledge: (\S+)/.exec(plainText(ana.data))![1]!;
    expect(link.startsWith(`${origin}/components/`) || link.startsWith(`${origin}/systems/`)).toBe(true);
    await page.goto(link);
    await expect(page.getByRole('heading', { name: 'Opened from a reminder email' })).toBeVisible();
    const fromEmail = page.getByRole('dialog', { name: 'Acknowledge reminder' });
    await expect(fromEmail).toBeVisible();
    await fromEmail.getByLabel('What was done').fill('New certificate requested from the internal CA.');
    await fromEmail.getByRole('button', { name: 'Acknowledge' }).click();
    await expect(fromEmail).toBeHidden();
    await expect(page).not.toHaveURL(/acknowledge=/);
    const section = page.locator('#sec-panel-reminders');
    await expect(section).toContainText('Acknowledged');
    await expect(section).toContainText('New certificate requested from the internal CA.');
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page);
    }

    // 8. The log has both acknowledgements, with who and the note.
    await page.goto('/admin/reminders/log?state=acknowledged');
    await expect(page.locator('.reg__status [role="status"]')).toHaveText('2 entries · last 7 days');
    await expect(page.locator('.logtbl')).toContainText('Rotation booked with the bank for Monday.');
    await expect(page.locator('.logtbl')).toContainText('Administrator');
  } finally {
    try {
      await putBack(page);
    } finally {
      await sink.close();
    }
  }
});

test('reminders: an Administrator sees what a reminder email looks like, in HTML and plain text, under the app’s Content-Security-Policy', async ({ page }) => {
  const refused: string[] = [];
  page.on('console', (message) => {
    if (/Content Security Policy/i.test(message.text())) {
      refused.push(message.text());
    }
  });
  await page.addInitScript(() => {
    document.addEventListener('securitypolicyviolation', (event) => console.error(`Content Security Policy: ${event.violatedDirective} ${event.blockedURI}`));
  });
  // The page is served with the policy the API puts on it (the dev server sends none); the frame's document inherits it.
  await page.route(/\/settings\/reminders\/preview$/, async (route) => {
    const response = await route.fetch();
    await route.fulfill({ response, headers: { ...response.headers(), 'content-security-policy': APP_POLICY } });
  });

  try {
    await signIn(page);
    await page.goto('/settings/reminders');
    await page.getByRole('link', { name: 'See what a reminder email looks like' }).click();
    await expect(page.getByRole('heading', { level: 1, name: 'What a reminder email looks like' })).toBeVisible();

    // The development administrator has no address, so nothing would go to them: an example, said so.
    await expect(page.getByRole('heading', { name: 'An example: nothing is due for you' })).toBeVisible();
    await expect(page.locator('.mailwin__hdr dd')).toHaveText('VITALS: 3 things need attention on Harbor HR and Permit Portal');

    // The HTML version, in a frame that can run nothing, keeps its own look (inline styles, under the policy).
    const frame = page.locator('iframe.mailframe');
    await expect(frame).toHaveAttribute('sandbox', '');
    const email = page.frameLocator('iframe.mailframe');
    await expect(email.getByText('harbor.riverton.example (TLS)', { exact: true })).toBeVisible();
    await expect(email.getByText('Hello Administrator,')).toBeVisible();
    expect(await email.locator('body').evaluate((body) => getComputedStyle(body).backgroundColor)).toBe('rgb(230, 233, 236)');

    // The plain-text version beside it.
    const plain = page.getByRole('region', { name: 'Plain-text version' }).locator('pre');
    await expect(plain).toContainText('VITALS reminders · ');
    await expect(plain).toContainText('* Certificate: harbor.riverton.example (TLS)');
    await expect(plain).toContainText('* Review overdue: Permit Portal needs its review');

    // The page in both themes; the email (always light), which axe can't enter in a frame that runs nothing, on a page of its own.
    for (const theme of ['Light', 'Dark'] as const) {
      await chooseTheme(page, theme);
      await expectAccessible(page, ['iframe.mailframe']);
    }

    const preview = (await api(page, 'GET', '/reminders/preview')).json as { html: string };
    const alone = await page.context().newPage();
    await alone.setContent(preview.html);
    await expectAccessible(alone);
    await alone.close();

    // On a phone the two versions stack and nothing scrolls sideways.
    await page.setViewportSize({ width: 390, height: 844 });
    await expect(email.getByText('harbor.riverton.example (TLS)', { exact: true })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
    await expectAccessible(page, ['iframe.mailframe']);
    expect(refused).toEqual([]);
  } finally {
    await page.goto('about:blank');
    const preferences = (await api(page, 'GET', '/me/preferences')).json as Record<string, unknown>;
    expect((await api(page, 'PUT', '/me/preferences', { ...preferences, theme: 'system' })).status).toBe(200);
  }
});
