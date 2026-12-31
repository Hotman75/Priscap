import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const start = (page: Page) => page.locator('.print-start');
const thumbnails = (page: Page) => page.locator('.pages-rail li:has(img)');

async function open(page: Page, screen: 'scan' | 'copy', scanner = '') {
  await page.goto(`/?printers=ready${scanner && `&scan=${scanner}`}`);
  await page.locator('.top-bar-tab').nth(screen === 'scan' ? 1 : 2).click();
}

/** @param name Of the picture, for a person to look at. */
async function check(page: Page, name: string) {
  await expectNothingCut(page);
  await expectAccessible(page);
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/${name}.png` });
}

for (const colorScheme of ['light', 'dark'] as const) {
  for (const locale of ['en-US', 'fr-FR'] as const) {
    test.describe(`${colorScheme}, ${locale}`, () => {
      test.use({ colorScheme, locale });

      test('every state of a scan', async ({ page }) => {
        const look = (name: string) => check(page, `scan-${name}-${colorScheme}-${locale}`);
        await open(page, 'scan', 'feeder');
        await expect(start(page)).toBeEnabled();
        await page.locator('.print-more').click();
        await look('ready');
        await start(page).click();
        await expect(page.locator('.run progress')).toBeVisible();
        await look('running');
        await expect(page.locator('#root input[type=text]')).toBeVisible({ timeout: 10_000 });
        await expect(thumbnails(page)).toHaveCount(3);
        await look('pages');
        await start(page).click();
        await expect(page.locator('.message-ok')).toBeVisible();
        await look('saved');
      });

      test('a jam, a forgotten scan, a crop', async ({ page }) => {
        // Five screens, each looked at in full.
        test.slow();
        const look = (name: string) => check(page, `scan-${name}-${colorScheme}-${locale}`);
        await open(page, 'scan', 'jam');
        await start(page).click();
        await expect(page.locator('.message-blocked')).toBeVisible({ timeout: 10_000 });
        await look('jam');
        await page.locator('.disclosure summary').first().click();
        await look('rollers');
        await open(page, 'scan', 'unfinished');
        await expect(page.locator('.message-banner')).toBeVisible();
        await look('unfinished');
        await page.locator('.message-banner .button-quiet').click();
        await expect(page.getByRole('alertdialog')).toBeVisible();
        await look('discard');
        await open(page, 'scan', 'photo');
        await start(page).click();
        await page.locator('.pages .message-banner .button').click({ timeout: 10_000 });
        await look('photo');
        await open(page, 'scan', 'blank');
        await start(page).click();
        await expect(page.locator('#root input[type=text]')).toBeVisible({ timeout: 10_000 });
        await expect(thumbnails(page).last().getByRole('button').first()).toHaveAttribute('aria-current', 'true');
        await page.locator('.pages .message-banner .button').click();
        await expect(thumbnails(page).nth(1).getByRole('button').first()).toHaveAttribute('aria-current', 'true');
        await look('blank');
        await open(page, 'scan', 'stuck');
        await start(page).click();
        await expect(page.locator('#root input[type=text]')).toBeVisible({ timeout: 10_000 });
        await page.locator('.pages .message-banner .button').click();
        await expect(thumbnails(page).nth(1).getByRole('button').first()).toHaveAttribute('aria-current', 'true');
        await look('stuck');
        await page.locator('.pages .message-banner .button').last().click();
        await expect(page.locator('.pages .message-banner')).toHaveCount(0);
      });

      test('a feeder that keeps failing', async ({ page }) => {
        await open(page, 'scan', 'worn');
        await start(page).click();
        await expect(page.locator('details[open]')).toBeVisible({ timeout: 10_000 });
        await check(page, `scan-worn-${colorScheme}-${locale}`);
      });

      test('every state of a copy', async ({ page }) => {
        const look = (name: string) => check(page, `copy-${name}-${colorScheme}-${locale}`);
        await open(page, 'copy');
        await expect(page.locator('.print-rows')).toBeVisible();
        await look('glass');
        await start(page).click();
        await expect(thumbnails(page)).toHaveCount(1, { timeout: 10_000 });
        await look('page');
        await open(page, 'copy', 'feeder');
        await expect(page.locator('.print-stage .button')).toBeVisible();
        await look('feeder');
        await start(page).click();
        await expect(page.locator('.run .message-ok')).toBeVisible({ timeout: 20_000 });
        await look('printed');
      });
    });
  }
}

test('a scan is resumed after a jam, and its first page is kept', async ({ page }) => {
  await open(page, 'scan', 'jam');
  await start(page).click();
  await expect(page.getByText('Your page is kept.')).toBeVisible({ timeout: 10_000 });
  await expect(page.getByText('The last page may be damaged.')).toBeVisible();
  await expect(page.getByText('From page 2')).toBeVisible();
  await button(page, 'Resume').click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  expect(await thumbnails(page).count()).toBeGreaterThan(1);
});

test('a feeder that keeps failing shows how to clean it', async ({ page }) => {
  await open(page, 'scan', 'jam');
  await start(page).click();
  await expect(page.getByText('Does it keep happening?')).toBeVisible({ timeout: 10_000 });
  await expect(page.getByText('The feeder rollers may be dirty.')).toBeHidden();
  await open(page, 'scan', 'worn');
  await start(page).click();
  await expect(page.getByText('Feeder trouble in the last 30 days: 3 times')).toBeVisible({ timeout: 10_000 });
  await expect(page.getByText('The feeder rollers may be dirty.')).toBeVisible();
});

test('a page joins the others, is turned, deleted and brought back', async ({ page }) => {
  await open(page, 'scan');
  await start(page).click();
  await expect(thumbnails(page)).toHaveCount(1, { timeout: 10_000 });
  await button(page, 'Add a page').click();
  await start(page).click();
  await expect(thumbnails(page)).toHaveCount(2, { timeout: 10_000 });
  await button(page, 'Turn right').click();
  await expect(button(page, 'Undo: turn')).toBeVisible();
  await button(page, 'Delete the page').click();
  await expect(thumbnails(page)).toHaveCount(1);
  await button(page, 'Undo: deletion').click();
  await expect(thumbnails(page)).toHaveCount(2);
});

for (const [scanner, note] of [
  ['', null],
  ['otherText', 'The text will be read as “French”'],
  ['noText', 'Windows cannot read any text on this computer.'],
] as const) {
  test(`a searchable PDF, ${scanner || 'usual'}`, async ({ page }) => {
    await open(page, 'scan', scanner);
    await start(page).click();
    await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
    await page.getByLabel('Format', { exact: true }).selectOption('searchablePdf');
    const reading = page.locator('.setting-row-note[role=status]');
    if (note) await expect(reading).toContainText(note);
    else await expect(reading).toHaveCount(0);
    await check(page, `scan-searchable-${scanner || 'usual'}`);
    await start(page).click();
    await expect(page.locator(scanner === 'noText' ? '.message-blocked' : '.message-ok')).toBeVisible();
    await check(page, `scan-searchable-${scanner || 'usual'}-saved`);
  });
}

test('pages saved as one TIFF file', async ({ page }) => {
  await open(page, 'scan');
  await start(page).click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  await page.getByLabel('Format', { exact: true }).selectOption('tiff');
  await expect(page.getByLabel('Quality', { exact: true })).toHaveCount(0);
  await button(page, 'Save as TIFF').click();
  await expect(page.locator('.message-ok')).toBeVisible();
});

test('pages saved as a file to be archived', async ({ page }) => {
  await open(page, 'scan');
  await start(page).click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  await page.getByLabel('Format', { exact: true }).selectOption('archivePdf');
  await expect(page.getByLabel('Quality', { exact: true })).toBeVisible();
  await check(page, 'scan-archive');
  await button(page, 'Save as PDF/A').click();
  await expect(page.locator('.message-ok')).toBeVisible();
});

for (const [format, name] of [['word', 'Word'], ['openDocument', 'LibreOffice'], ['plainText', 'text'], ['markdown', 'Markdown'], ['webPage', 'simple HTML'], ['epub', 'EPUB'], ['slides', 'PowerPoint']] as const) {
  test(`the text of pages saved for ${name}`, async ({ page }) => {
    await open(page, 'scan');
    await start(page).click();
    await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
    await page.getByLabel('Format', { exact: true }).selectOption(format);
    await expect(page.getByText('Only the text read on the pages is saved')).toBeVisible();
    await expect(page.getByLabel('Quality', { exact: true })).toHaveCount(0);
    await check(page, `scan-${format}`);
    await button(page, `Save as ${name}`).click();
    await expect(page.locator('.message-ok')).toBeVisible();
  });
}

test('pages saved as a web page that keeps their layout', async ({ page }) => {
  await open(page, 'scan');
  await start(page).click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  await page.getByLabel('Format', { exact: true }).selectOption('webLayout');
  await expect(page.getByText('a word or an amount can be misread')).toBeVisible();
  await expect(page.getByText('Only the text read on the pages is saved')).toHaveCount(0);
  await expect(page.getByLabel('Quality', { exact: true })).toHaveCount(0);
  await check(page, 'scan-webLayout');
  await button(page, 'Save as web page').click();
  await expect(page.locator('.message-ok')).toBeVisible();
});

for (const [format, name, note] of [['excel', 'Excel', 'Each page becomes a sheet'], ['openSpreadsheet', 'LibreOffice Calc', 'Each page becomes a sheet'], ['csv', 'CSV', 'The rows of the pages follow one another']] as const) {
  test(`pages saved as a spreadsheet: ${format}`, async ({ page }) => {
    await open(page, 'scan');
    await start(page).click();
    await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
    await page.getByLabel('Format', { exact: true }).selectOption(format);
    await expect(page.getByText(note)).toBeVisible();
    await expect(page.getByText('Only the text read on the pages is saved')).toHaveCount(0);
    await expect(page.getByLabel('Quality', { exact: true })).toHaveCount(0);
    await check(page, `scan-${format}`);
    await button(page, `Save as ${name}`).click();
    await expect(page.locator('.message-ok')).toBeVisible();
  });
}

test('pages stay as they are while they are saved', async ({ page }) => {
  await open(page, 'scan', '&slow=3000&slowed=pages.save');
  await start(page).click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  await expect(button(page, 'Turn right')).toBeVisible();
  await start(page).click();
  await expect(start(page)).toHaveText('Saving…');
  await expect(button(page, 'Turn right')).toHaveCount(0);
  await expect(page.locator('.correct-way')).toHaveAttribute('aria-disabled', 'true');
  await expect(page.locator('.message-ok')).toBeVisible();
});

test('the text of pages is not saved when Windows cannot read it', async ({ page }) => {
  await open(page, 'scan', 'noText');
  await start(page).click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  await page.getByLabel('Format', { exact: true }).selectOption('word');
  await expect(page.locator('.setting-row-note[role=status]')).toContainText('Windows cannot read any text');
  await button(page, 'Save as Word').click();
  await expect(page.locator('.message-blocked')).toBeVisible();
});

test('a language added to Windows is seen on the way back', async ({ page }) => {
  await open(page, 'scan', 'textAdded');
  await start(page).click();
  await expect(button(page, 'Save as PDF')).toBeVisible({ timeout: 10_000 });
  await page.getByLabel('Format', { exact: true }).selectOption('searchablePdf');
  const reading = page.locator('.setting-row-note[role=status]');
  await expect(reading).toBeVisible();
  await page.evaluate(() => window.dispatchEvent(new Event('focus')));
  await expect(reading).toHaveCount(0);
  await start(page).click();
  await expect(page.locator('.message-ok')).toBeVisible();
});

test('an unsaved scan is not closed without a question', async ({ page }) => {
  await open(page, 'scan');
  await start(page).click();
  await button(page, 'Close this scan').click({ timeout: 10_000 });
  await button(page, 'Keep it').click();
  await expect(thumbnails(page)).toHaveCount(1);
  await button(page, 'Close this scan').click();
  await button(page, 'Throw it away').click();
  await expect(page.getByText('Place your page on the glass')).toBeVisible();
});

test('a scan goes on to the printing screen', async ({ page }) => {
  await open(page, 'scan');
  await start(page).click();
  await page.locator('.print-panel-body').getByRole('button', { name: 'Print', exact: true }).click({ timeout: 10_000 });
  await expect(page.locator('.preview-table img')).toBeVisible();
});

test('the stack of the feeder is printed as soon as it is read', async ({ page }) => {
  await open(page, 'copy', 'feeder');
  await expect(page.getByText('Copy from the feeder')).toBeVisible();
  await start(page).click();
  await expect(page.locator('.run .message-ok')).toBeVisible({ timeout: 20_000 });
});

test('a jam never prints a copy that nobody has looked at', async ({ page }) => {
  await open(page, 'copy', 'jam');
  await expect(page.getByText('Copy from the feeder')).toBeVisible();
  await start(page).click();
  await expect(page.getByText('A sheet is stuck in the feeder.')).toBeVisible({ timeout: 10_000 });
  await expect(page.locator('.run progress')).toHaveCount(0);
  await button(page, 'Resume').click();
  await expect(thumbnails(page)).toHaveCount(4, { timeout: 10_000 });
  await expect(page.locator('.run')).toHaveCount(0);
  await button(page, 'Print the copy').click();
  await expect(page.locator('.run .message-ok')).toBeVisible({ timeout: 20_000 });
});

test('a printer without a scanner says so', async ({ page }) => {
  await open(page, 'copy', 'none');
  await expect(page.getByText('This printer has no scanner')).toBeVisible();
});

test('a copy to look at first is still not printed after a jam', async ({ page }) => {
  await open(page, 'copy', 'jam');
  await button(page, 'Preview first').click();
  await expect(page.getByText('A sheet is stuck in the feeder.')).toBeVisible({ timeout: 10_000 });
  await button(page, 'Resume').click();
  await expect(thumbnails(page)).toHaveCount(4, { timeout: 10_000 });
  await expect(button(page, 'Print the copy')).toBeEnabled();
  await page.waitForTimeout(500);
  await expect(page.locator('.run')).toHaveCount(0);
});

test('a copy that was stopped says that pages are missing', async ({ page }) => {
  await open(page, 'copy', 'feeder');
  await expect(page.getByText('Copy from the feeder')).toBeVisible();
  await start(page).click();
  await thumbnails(page).first().waitFor();
  await button(page, 'Stop').click();
  await expect(page.getByText('Reading was stopped before the end.')).toBeVisible();
  await expect(button(page, 'Resume')).toBeVisible();
  await expect(button(page, 'Print the copy')).toHaveCount(0);
});

test('a copy waits for the user when the printer changes on the way', async ({ page }) => {
  await page.goto('/?printers=several&scan=feeder');
  await page.locator('.top-bar-tab').nth(2).click();
  await expect(page.getByText('Copy from the feeder')).toBeVisible();
  await start(page).click();
  await page.locator('.top-bar-device').click();
  await page.locator('.printer-menu > button').nth(1).click();
  // Choosing a printer shows it.
  await page.locator('.top-bar-tab').nth(2).click();
  await expect(page.getByText('Check them, then print the copy.')).toBeVisible({ timeout: 10_000 });
  await expect(page.locator('.run')).toHaveCount(0);
  await expect(thumbnails(page)).toHaveCount(3);
});

test('a copy that was not printed is not closed without a question', async ({ page }) => {
  await open(page, 'copy');
  await start(page).click();
  await button(page, 'Close this copy').click({ timeout: 10_000 });
  await button(page, 'Keep it').click();
  await expect(thumbnails(page)).toHaveCount(1);
  await start(page).click();
  await expect(page.locator('.run .message-ok')).toBeVisible({ timeout: 20_000 });
});

test('ink chosen for one copy ends with it, the other settings stay', async ({ page }) => {
  await open(page, 'copy');
  await button(page, 'More settings').click();
  const ink = page.getByLabel('Ink', { exact: true });
  await expect(ink).toHaveValue('none');
  await ink.selectOption('strong');
  await page.getByLabel('Quality', { exact: true }).selectOption('high');
  await check(page, 'copy-ink');
  await start(page).click();
  await expect(thumbnails(page)).toHaveCount(1, { timeout: 10_000 });
  await start(page).click();
  await expect(page.locator('.run .message-ok')).toBeVisible({ timeout: 20_000 });
  await button(page, 'Copy something else').click();
  await button(page, 'More settings').click();
  await expect(ink).toHaveValue('none');
  await expect(page.getByLabel('Quality', { exact: true })).toHaveValue('high');
});
