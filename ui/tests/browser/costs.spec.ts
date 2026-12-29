import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const title = (page: Page) => page.getByRole('heading', { level: 1 });
const button = (page: Page, name: string | RegExp) => page.getByRole('button', { name, exact: typeof name === 'string' });
const main = (page: Page) => page.locator('main');

async function capture(page: Page, name: string) {
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/${name}.png` });
}

async function open(page: Page, scenario: string, upkeep = 'Ink and maintenance', link: RegExp | null = null) {
  await page.goto(`/?printers=${scenario}`);
  await button(page, upkeep).click();
  if (link) await button(page, link).click();
}

const logs = { ready: '200 pages', levelsEarly: 'The log fills itself in.', pagesUncounted: 'does not say how many pages', cartridgeUnsure: 'Maybe several cartridges' };
const comparisons = {
  ready: 'Pays for itself in just over 2 years',
  costsEmpty: 'Fill in both values to see the result.',
  costsWorse: 'Your cartridges remain the better choice.',
  costsPlanSmall: 'It is 10 pages short each month',
  levelsEarly: 'It takes at least 30 days',
  costsUnpriced: 'The price of a cartridge is missing.',
  costsLevelsHigh: 'Your levels have not dropped enough yet.',
};

for (const [locale, upkeep, log, compare] of [
  ['en-US', 'Ink and maintenance', /^Cartridge log/, /^Compare costs/],
  ['fr-FR', 'Encre et entretien', /^Journal des cartouches/, /^Comparer les coûts/],
] as const) {
  test.describe(locale, () => {
    test.use({ locale, colorScheme: locale === 'en-US' ? 'light' : 'dark' });
    for (const [kind, link, scenarios] of [['log', log, logs], ['compare', compare, comparisons]] as const)
      for (const [scenario, expected] of Object.entries(scenarios))
        test(`${kind}, ${scenario}`, async ({ page }) => {
          await open(page, scenario, upkeep, link);
          await expect(title(page)).toHaveText(link);
          if (locale === 'en-US') await expect(main(page)).toContainText(expected);
          await expectNothingCut(page);
          await expectAccessible(page);
          await capture(page, `${kind}-${scenario}-${locale}`);
        });
  });
}

test('the page of the ink leads to both screens, and back', async ({ page }) => {
  await open(page, 'ready');
  await expect(button(page, /^Cartridge log/)).toContainText('Black cartridge in place since November 8');
  await expect(button(page, /^Compare costs/)).toContainText('About €10 per month with your cartridges');
  await button(page, /^Cartridge log/).scrollIntoViewIfNeeded();
  await capture(page, 'follow-links');
  await button(page, /^Cartridge log/).click();
  await button(page, 'Ink and maintenance').click();
  await expect(title(page)).toHaveText('Ink and maintenance');
});

test('a printer that gives no level offers neither', async ({ page }) => {
  await open(page, 'levelsUnknown');
  await expect(main(page)).toContainText('does not give its levels');
  await expect(button(page, /^(Cartridge log|Compare costs)/)).toHaveCount(0);
});

test('a log that could not be read is read again', async ({ page }) => {
  await open(page, 'logUnread', undefined, /^Cartridge log/);
  await expect(main(page)).toContainText('The log could not be read.');
  await button(page, 'Try again').click();
  await expect(main(page)).toContainText('200 pages');
});

test('the price of a cartridge of the log is added, changed, then forgotten', async ({ page }) => {
  await open(page, 'ready', undefined, /^Cartridge log/);
  await button(page, 'Add the price').click();
  const field = page.getByLabel('Price of this cartridge');
  await expect(field).toBeFocused();
  await field.fill('free');
  await field.press('Enter');
  await expect(page.getByRole('alert')).toContainText('€20.00');
  await capture(page, 'log-price');
  await field.fill('24.9');
  await button(page, 'Save').click();
  await expect(main(page)).toContainText('Bought for €24.90');
  await expect(button(page, 'Add the price')).toHaveCount(0);
  // The keyboard returns where it came from.
  const change = button(page, 'Change the price').last();
  await expect(change).toBeFocused();
  await change.click();
  await field.fill('');
  await field.press('Enter');
  await expect(main(page)).toContainText('Price not given');
  await button(page, 'Add the price').click();
  await field.press('Escape');
  await expect(field).toHaveCount(0);
  await expect(title(page)).toHaveText('Cartridge log');
});

test('the last price given is confirmed for a new cartridge by saving it as it is', async ({ page }) => {
  await open(page, 'cartridgeUnsure', undefined, /^Cartridge log/);
  await expect(main(page)).toContainText('Last price given: €20.00');
  const change = button(page, 'Change the price').first();
  // Which cartridge, and when: the text of the button does not say it.
  await expect(change).toHaveAccessibleDescription(/^Black cartridge .*Nov/);
  await change.click();
  await page.getByLabel('Price of this cartridge').press('Enter');
  await expect(main(page)).not.toContainText('Last price given');
  await expect(main(page)).toContainText('Bought for €20.00');
});

test('a price of the log that cannot be kept stays typed', async ({ page }) => {
  await open(page, 'priceStuck', undefined, /^Cartridge log/);
  await button(page, 'Add the price').click();
  const field = page.getByLabel('Price of this cartridge');
  await field.fill('30');
  await field.press('Enter');
  await expect(page.getByRole('alert')).toContainText('could not be saved');
  await expect(field).toHaveValue('30');
});

test('an offer is compared as soon as it is typed, and is still there afterwards', async ({ page }) => {
  await open(page, 'costsEmpty', undefined, /^Compare costs/);
  await page.getByLabel('Price per month').fill('5');
  await page.getByLabel('Pages included').fill('50');
  await page.getByLabel('Price of the printer').fill('250');
  await page.getByLabel('Ink per page, in cents').fill('2');
  await page.getByLabel('Ink per page, in cents').press('Enter');
  await expect(page.getByRole('region', { name: 'An ink subscription' })).toContainText('About €5 less per month');
  await expect(page.getByRole('region', { name: 'A tank printer' })).toContainText('Pays for itself in just over 2 years');
  await button(page, 'Ink and maintenance').click();
  await button(page, /^Compare costs/).click();
  await expect(page.getByLabel('Price per month')).toHaveValue('€5');
  await expect(page.getByLabel('Pages included')).toHaveValue('50');
  await expect(page.getByLabel('Ink per page, in cents')).toHaveValue('2');
});

test('what cannot be understood in an offer says what to type', async ({ page }) => {
  await open(page, 'ready', undefined, /^Compare costs/);
  const cents = page.getByLabel('Ink per page, in cents');
  await cents.fill('€0.02');
  await cents.press('Enter');
  await expect(page.getByRole('alert')).toContainText('Type a number of cents, such as 0.5.');
  await cents.fill('0.5');
  await cents.press('Enter');
  await expect(page.getByRole('alert')).toHaveCount(0);
  const pages = page.getByLabel('Pages included');
  await pages.fill('0');
  await pages.press('Enter');
  await expect(page.getByRole('alert')).toContainText('Type a number of pages');
});

test('a missing price leads to where the prices are typed', async ({ page }) => {
  await open(page, 'costsUnpriced', undefined, /^Compare costs/);
  await button(page, 'Enter the cartridge prices').click();
  await expect(page.getByLabel('Price of your cartridge: Color')).toBeVisible();
});
