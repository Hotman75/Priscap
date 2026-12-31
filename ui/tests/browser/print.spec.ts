import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });

async function open(page: Page, parameters = '') {
  await page.goto(`/?printers=ready${parameters}`);
  await button(page, 'Print').first().click();
}

async function openDocument(page: Page, parameters = '') {
  await open(page, parameters);
  await button(page, 'Choose a file').click();
}

const start = (page: Page) => page.locator('.print-start');

/** @param name Of the picture, for a person to look at. */
async function check(page: Page, name: string) {
  await expectNothingCut(page);
  await expectAccessible(page);
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/print-${name}.png` });
}

for (const colorScheme of ['light', 'dark'] as const) {
  for (const locale of ['en-US', 'fr-FR'] as const) {
    test.describe(`${colorScheme}, ${locale}`, () => {
      test.use({ colorScheme, locale });

      test('every state of the screen', async ({ page }) => {
        const look = (name: string) => check(page, `${name}-${colorScheme}-${locale}`);
        await page.goto('/?printers=ready');
        await page.locator('.top-bar-tab', { hasText: /^(Print|Imprimer)$/ }).click();
        await expect(page.locator('.print-drop')).toBeVisible();
        await look('empty');
        await page.locator('.print-drop .button-main').click();
        await expect(page.locator('.preview-table img')).toBeVisible();
        await look('ready');
        await page.locator('.print-more').click();
        await look('more');
        await page.keyboard.press('Escape');
        await expect(page.locator('.print-more')).toBeFocused();
        await start(page).click();
        await expect(page.locator('.run progress')).toBeVisible();
        await look('running');
        await expect(page.locator('.run .message')).toBeVisible({ timeout: 10_000 });
        await look('completed');
      });
    });
  }
}

test('a shadow tells that the settings go on under the button', async ({ page }) => {
  await openDocument(page);
  const panel = page.locator('.print-panel-body');
  const shadows = () =>
    panel.evaluate((e) => ['::before', '::after'].map((side) => Number(getComputedStyle(e, side).opacity)));
  await expect.poll(shadows).toEqual([0, 1]);
  // The shadows take no room: the first setting stays where the padding puts it, and the last one too.
  const edges = await panel.evaluate((e) => {
    e.scrollTop = e.scrollHeight;
    const [box, last, style] = [e.getBoundingClientRect(), e.lastElementChild!.getBoundingClientRect(), getComputedStyle(e)];
    const first = e.firstElementChild!.getBoundingClientRect().top + e.scrollTop - box.top;
    return { top: first - parseFloat(style.paddingTop), bottom: box.bottom - last.bottom - parseFloat(style.paddingBottom) };
  });
  expect(Math.abs(edges.top)).toBeLessThan(1.5);
  expect(Math.abs(edges.bottom)).toBeLessThan(1.5);
  await expect.poll(shadows).toEqual([1, 0]);
});

test('two sides are shown side by side, and a page can be left out', async ({ page }) => {
  await openDocument(page);
  await page.getByLabel('Pages', { exact: true }).fill('1-3');
  await page.getByLabel('Two-sided').selectOption('twoSidedLongEdge');
  await expect(page.locator('.preview-rail li')).toHaveCount(2);
  await page.locator('.preview-rail button').nth(1).click();
  await expect(page.locator('.preview-table img')).toHaveCount(1);
  await expect(page.locator('.preview-table .sheet')).toHaveCount(2);
  await expect(page.locator('.print-panel footer')).toContainText('3 pages, 2 sheets');
  await check(page, 'two-sided');
});

test('pages that do not exist are told next to the field', async ({ page }) => {
  await openDocument(page);
  await page.getByLabel('Pages', { exact: true }).fill('9');
  await expect(page.locator('.setting-row-error')).toBeVisible();
  await expect(start(page)).toHaveAttribute('aria-disabled', 'true');
  await check(page, 'wrong-pages');
});

test('an enlarged page scrolls, a sideways one stays whole', async ({ page }) => {
  await openDocument(page);
  const table = page.locator('.preview-table');
  const overflow = () => table.evaluate((element) => [element.scrollWidth - element.clientWidth, element.scrollHeight - element.clientHeight]);
  await expect(page.locator('.preview-table img')).toBeVisible();
  expect(await overflow()).toEqual([0, 0]);
  await page.locator('.print-more').click();
  await page.getByLabel('Direction').selectOption('landscape');
  await page.keyboard.press('Escape');
  await expect(page.locator('.preview-table .sheet-turned')).toBeVisible();
  expect(await overflow()).toEqual([0, 0]);
  const [sheet, image] = await Promise.all(['.preview-table .sheet', '.preview-table img'].map((each) => page.locator(each).boundingBox()));
  expect(sheet!.width).toBeGreaterThan(sheet!.height);
  for (const side of ['x', 'y', 'width', 'height'] as const) expect(Math.abs(sheet![side] - image![side])).toBeLessThan(1);
  await check(page, 'sideways');
  await page.locator('.preview .icon-button').nth(1).click();
  await page.locator('.preview .icon-button').nth(1).click();
  expect((await overflow())[0]).toBeGreaterThan(50);
  await check(page, 'enlarged');
});

test('settings are found by their name, or because they changed', async ({ page }) => {
  await openDocument(page);
  await page.locator('.print-more').click();
  const drawer = page.locator('.more-settings');
  await drawer.getByRole('searchbox').fill('COPIES');
  await expect(drawer.locator('.setting-row').first()).toContainText('Copies');
  await drawer.getByRole('searchbox').fill('zzz');
  await expect(drawer.locator('.more-settings-none')).toBeVisible();
  await drawer.getByRole('searchbox').fill('');
  await drawer.getByRole('checkbox').first().check();
  await expect(drawer.locator('.setting-row')).toHaveCount(0);
  await page.getByLabel('Quality').selectOption('draft');
  await expect(drawer.locator('.setting-row')).toHaveCount(1);
});

test('ink is normal until the user wants less, for all prints or for one', async ({ page }) => {
  await openDocument(page);
  const ink = page.getByLabel('Ink', { exact: true });
  await expect(ink).toHaveValue('none');
  await page.getByRole('button', { name: 'App settings' }).click();
  await page.getByRole('radio', { name: 'Saving', exact: true }).click({ force: true });
  await check(page, 'preferences-ink');
  await page.getByRole('button', { name: 'Close', exact: true }).click();
  await expect(ink).toHaveValue('balanced');
  await ink.selectOption('strong');
  await expect(page.getByText('about 41% less ink')).toBeVisible();
  await page.getByText('about 41% less ink').scrollIntoViewIfNeeded();
  await check(page, 'ink-strong');
  // The estimate follows the sheet in sight.
  await page.getByRole('button', { name: 'Sheet 2', exact: true }).click();
  await expect(page.getByText('almost nothing to save')).toBeVisible();
});

test('photo paper prints on one side, and says so', async ({ page }) => {
  await openDocument(page);
  await page.getByRole('radio', { name: 'Photo' }).click({ force: true });
  await page.getByLabel('Two-sided').selectOption('twoSidedLongEdge');
  await expect(page.locator('.print-stage .message')).toBeVisible();
  await check(page, 'photo');
});

test('a locked document asks for its password', async ({ page }) => {
  await openDocument(page, '&print=locked');
  const field = page.locator('input[type=password]');
  await field.fill('wrong');
  await field.press('Enter');
  await expect(page.locator('.print-drop .message')).toBeVisible();
  await check(page, 'locked');
  await field.fill('open');
  await field.press('Enter');
  await expect(page.locator('.print-panel h1')).toHaveText('Contract.pdf');
});

test('an obstacle is told, and can be passed', async ({ page }) => {
  await openDocument(page, '&print=noPaper');
  await start(page).click();
  await expect(start(page)).toHaveText('Print anyway');
  await check(page, 'obstacle');
  await start(page).click();
  await expect(page.locator('.run')).toBeVisible();
});

for (const scenario of ['stopped', 'lost', 'unknown', 'refused', 'noOffer', 'longName']) {
  test(`when it goes wrong: ${scenario}`, async ({ page }) => {
    await openDocument(page, `&print=${scenario}`);
    if (scenario !== 'noOffer') await start(page).click();
    if (scenario === 'longName') await expect(page.locator('.run')).toBeVisible();
    else await expect(page.locator('.print .message').first()).toBeVisible();
    await check(page, scenario);
  });
}

test('a print that waits for paper can be told that there is some', async ({ page }) => {
  await page.goto('/?printers=paperAdded&print=stopped');
  await button(page, 'Print').first().click();
  await button(page, 'Choose a file').click();
  await start(page).click();
  await expect(page.locator('.run .message')).toContainText('It can’t find any paper.');
  await button(page, 'I added paper').click();
  await expect(page.getByText('The printer doesn’t see the paper yet.')).toBeVisible();
  await check(page, 'paper-not-seen');
  await button(page, 'I added paper').click();
  await expect(button(page, 'I added paper')).toHaveCount(0);
  await expect(page.locator('.run .message')).toHaveText('It’s going again.');
  await expect(page.locator('.run-actions .button')).toHaveCount(1);
});

test('a picture cut before its end is told, and can be printed', async ({ page }) => {
  await openDocument(page, '&print=incomplete');
  await expect(page.getByText('This picture is incomplete.')).toBeVisible();
  await check(page, 'incomplete');
  await start(page).click();
  await expect(page.locator('.run')).toBeVisible();
});

test('a print can be canceled', async ({ page }) => {
  await openDocument(page, '&print=sending');
  await start(page).click();
  await page.locator('.run-actions .button').click();
  await expect(page.locator('.run .message')).toBeVisible();
  await button(page, 'Back to the settings').click();
  await expect(start(page)).toBeVisible();
});

test('a file dropped on any screen is opened for printing', async ({ page }) => {
  await page.goto('/?printers=ready');
  await expect(page.getByRole('heading').first()).toBeVisible();
  const files = await page.evaluateHandle(() => {
    const transfer = new DataTransfer();
    transfer.items.add(new File(['x'], 'Dropped.pdf', { type: 'application/pdf' }));
    return transfer;
  });
  await page.dispatchEvent('main', 'dragover', { dataTransfer: files });
  await expect(page.locator('.app[data-dropping]')).toBeVisible();
  await page.dispatchEvent('main', 'drop', { dataTransfer: files });
  await expect(page.locator('.print-panel h1')).toHaveText('Dropped.pdf');
  await expect(page.locator('.app[data-dropping]')).toHaveCount(0);
});

test('without a printer, the document waits for one', async ({ page }) => {
  await page.goto('/?printers=none');
  await page.locator('.top-bar-tab', { hasText: /^(Print|Imprimer)$/ }).click();
  await button(page, 'Choose a file').click();
  await expect(page.getByRole('heading', { name: 'Add a printer first' })).toBeVisible();
  await check(page, 'no-printer');
});

async function dropFiles(page: Page, names: string[]) {
  const files = await page.evaluateHandle((all) => {
    const transfer = new DataTransfer();
    for (const name of all) transfer.items.add(new File(['x'], name, { type: 'application/pdf' }));
    return transfer;
  }, names);
  await page.dispatchEvent('main', 'drop', { dataTransfer: files });
}

test('several documents are printed together', async ({ page }) => {
  await page.goto('/?printers=ready');
  await expect(page.getByRole('heading').first()).toBeVisible();
  await dropFiles(page, ['Report.pdf', 'Ticket.pdf', 'Letter.pdf']);
  await expect(page.locator('.print-panel h1')).toHaveText('3 documents together');
  await expect(page.locator('.print-panel .list li')).toHaveCount(3);
  await expect(page.locator('.print-panel')).toContainText('7 pages, 7 sheets');
  await check(page, 'together');
  await button(page, 'Remove: Ticket.pdf').click();
  await expect(page.locator('.print-panel h1')).toHaveText('2 documents together');
  await start(page).click();
  await expect(page.locator('.run')).toBeVisible();
});

test('one start is not promised by a printer that takes each side on its own', async ({ page }) => {
  await page.goto('/?printers=ready&print=sideBySide');
  await expect(page.getByRole('heading').first()).toBeVisible();
  await dropFiles(page, ['Report.pdf', 'Ticket.pdf']);
  await expect(page.locator('.print-panel')).toContainText('5 pages');
  await expect(page.locator('.print-panel .list li')).toHaveCount(2);
  await expect(page.locator('.print-panel')).not.toContainText('One start');
});

test('a protected file among several can be left out', async ({ page }) => {
  await page.goto('/?printers=ready');
  await expect(page.getByRole('heading').first()).toBeVisible();
  await dropFiles(page, ['Report.pdf', 'Locked.pdf', 'Letter.pdf']);
  await button(page, 'Leave this file out').click();
  await expect(page.locator('.print-panel .list li')).toHaveCount(2);
});

for (const colorScheme of ['light', 'dark'] as const) {
  test.describe(`${colorScheme}, in French`, () => {
    test.use({ locale: 'fr-FR', colorScheme });
    test('several documents fit', async ({ page }) => {
      await page.goto('/?printers=ready');
      await expect(page.getByRole('heading').first()).toBeVisible();
      await dropFiles(page, ['Report.pdf', 'Ticket.pdf', 'Letter.pdf']);
      await expect(page.locator('.print-panel .list li')).toHaveCount(3);
      await expect(start(page)).not.toHaveAttribute('aria-disabled');
      await check(page, `together-fr-${colorScheme}`);
    });
  });
}

test('a printer that waits for an answer about its color ink still offers black', async ({ page }) => {
  await page.goto('/?printers=inkToConfirm');
  await button(page, 'Print').first().click();
  await button(page, 'Choose a file').click();
  await button(page, 'Switch to black and white').click();
  await expect(button(page, 'Switch to black and white')).toHaveCount(0);
  await check(page, 'inkToConfirm');
});
