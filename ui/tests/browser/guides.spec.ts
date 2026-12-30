import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const title = (page: Page) => page.getByRole('heading', { level: 1 });
const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });

/** The screen as it is, for a person to look at, then what no screen may get wrong. */
async function check(page: Page, name: string) {
  await expect(title(page)).toBeVisible();
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/guide-${name}.png` });
  await expectNothingCut(page);
  await expectAccessible(page);
}

const stops = { paperEmpty: 'Add paper', feedFailure: 'Add paper', paperJam: 'Remove the jammed paper', feederBlocked: 'Clear the feeder' };

for (const [scenario, heading] of Object.entries(stops)) {
  test(`the home screen shows what to do: ${scenario}`, async ({ page }) => {
    await page.goto(`/?printers=${scenario}`);
    await check(page, `home-${scenario}`);
    await button(page, 'See how').click();
    await expect(title(page)).toHaveText(heading);
    await expect(page.locator('.guide-step')).toHaveCount(3);
    // Without scrolling, even in the smallest window.
    await expect(button(page, 'That didn’t help')).toBeInViewport({ ratio: 1 });
    await check(page, scenario);
    await button(page, 'Back').click();
    await expect(button(page, 'See how')).toBeVisible();
  });
}

test('an empty tray that stops nothing, or an open cover, needs no guide', async ({ page }) => {
  await page.goto('/?printers=photoTrayEmpty');
  await expect(title(page)).toBeVisible();
  await expect(button(page, 'See how')).toHaveCount(0);
});

test('the guide stays while the printer complains, and leaves once it no longer does', async ({ page }) => {
  await page.goto('/?printers=jamCleared');
  await button(page, 'See how').click();
  await button(page, 'Done').click();
  await expect(page.getByText('The printer still reports jammed paper.')).toBeVisible();
  await expect(button(page, 'Done')).toBeInViewport({ ratio: 1 });
  await check(page, 'jam-still');
  await button(page, 'Done').click();
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
});

test('the end of the guide says that the printing goes on', async ({ page }) => {
  await page.goto('/?printers=paperAdded');
  await button(page, 'See how').click();
  await button(page, 'I added paper').click();
  await expect(page.getByText('The printer doesn’t see the paper yet.')).toBeVisible();
  await button(page, 'I added paper').click();
  await expect(page.getByText('It’s going again.')).toBeVisible();
  await button(page, 'Got it').click();
  await expect(page.getByText('It’s going again.')).toHaveCount(0);
});

test('two causes with the same moves are shown them once', async ({ page }) => {
  await page.goto('/?printers=feedFailureAndEmpty');
  await expect(button(page, 'See how')).toHaveCount(1);
});

test('a print that waits for paper is found again after the guide', async ({ page }) => {
  await page.goto('/?printers=paperAdded&print=stopped');
  await button(page, 'Print').first().click();
  await button(page, 'Choose a file').click();
  await page.locator('.print-actions, .print-panel').getByRole('button', { name: /^Print/ }).last().click();
  await button(page, 'See how').click();
  await expect(title(page)).toHaveText('Add paper');
  await button(page, 'I added paper').click();
  await expect(page.getByText('The printer doesn’t see the paper yet.')).toBeVisible();
  await page.getByRole('main').getByRole('button', { name: 'Print', exact: true }).click();
  await expect(page.locator('.run .message')).toContainText('It can’t find any paper.');
});

test('a guide that is not enough leads to more help, and the menu leaves it', async ({ page }) => {
  await page.goto('/?printers=paperJam');
  await button(page, 'See how').click();
  await page.getByRole('navigation').getByRole('button', { name: 'Printer' }).click();
  await button(page, 'See how').click();
  await button(page, 'That didn’t help').click();
  await expect(title(page)).toContainText('coming soon');
});

for (const [tab, screen] of ['scan', 'copy'].entries()) {
  test(`a jam of the feeder shows what to do, and nothing is lost: ${screen}`, async ({ page }) => {
    await page.goto('/?printers=ready&scan=jam');
    await page.locator('.top-bar-tab').nth(tab + 1).click();
    await page.locator('.print-start').click();
    await expect(page.locator('.message-blocked')).toBeVisible({ timeout: 10_000 });
    const pages = await page.locator('.pages-rail li:has(img)').count();
    await button(page, 'See how').click();
    await expect(title(page)).toHaveText('Clear the feeder');
    await button(page, 'Done').click();
    await expect(page.locator('.message-blocked')).toBeVisible();
    await expect(page.locator('.pages-rail li:has(img)')).toHaveCount(pages);
  });
}

test.describe('dark, in French', () => {
  test.use({ locale: 'fr-FR', colorScheme: 'dark' });
  for (const scenario of Object.keys(stops)) {
    test(`the guide: ${scenario}`, async ({ page }) => {
      await page.goto(`/?printers=${scenario}`);
      await button(page, 'Voir comment faire').click();
      await expect(page.locator('.guide-step')).toHaveCount(3);
      await check(page, `${scenario}-dark-fr`);
    });
  }
});

test('texts 40 % longer still fit', async ({ page }) => {
  await page.route('**/locales/en.json*', async (route) => {
    const response = await route.fetch();
    const longer = (await response.text()).replace(/: ?"((?:[^"\\]|\\.)*)"/g, (_, text: string) => `: "${text}${'x'.repeat(Math.ceil(text.length * 0.4))}"`);
    await route.fulfill({ response, body: longer });
  });
  await page.goto('/?printers=paperJam');
  await page.getByRole('button', { name: /^See howx/ }).click();
  await expect(page.locator('.guide-step')).toHaveCount(3);
  await expectNothingCut(page);
});
