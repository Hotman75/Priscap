import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const title = (page: Page) => page.getByRole('heading', { level: 1 });
const button = (page: Page, name: string | RegExp) => page.getByRole('button', { name, exact: typeof name === 'string' });
const main = (page: Page) => page.locator('main');

async function capture(page: Page, name: string) {
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/${name}.png`, fullPage: true });
}

async function open(page: Page, scenario: string, upkeep = 'Ink and maintenance', link = /^Which (cartridges|toner) to buy/) {
  await page.goto(`/?printers=${scenario}`);
  await button(page, upkeep).click();
  await button(page, link).click();
}

const said = {
  ready: 'HP 62XL',
  fourInks: 'DR-243CL',
  referenceUnknown: 'Your printer does not give its references.',
  referenceHalfKnown: 'Your printer does not give all its references.',
  referencesNoted: 'Written down by you on January 2',
  referenceSubscribed: 'Sent to you by your subscription',
  referenceUnread: 'The printer did not answer.',
  levelsUnknown: 'sells nothing',
};

for (const [locale, upkeep, link] of [
  ['en-US', 'Ink and maintenance', /^Which (cartridges|toner) to buy/],
  ['fr-FR', 'Encre et entretien', /^Quel(les cartouches| toner) acheter/],
] as const) {
  test.describe(locale, () => {
    test.use({ locale, colorScheme: locale === 'en-US' ? 'light' : 'dark' });
    for (const [scenario, expected] of Object.entries(said))
      test(`supplies to buy, ${scenario}`, async ({ page }) => {
        await open(page, scenario, upkeep, link);
        await expect(title(page)).toHaveText(link);
        await expect(main(page).getByText(/sells nothing|ne vend rien/)).toBeVisible();
        if (locale === 'en-US') await expect(main(page)).toContainText(expected);
        await expectNothingCut(page);
        await expectAccessible(page);
        await capture(page, `buy-${scenario}-${locale}`);
      });
  });
}

test('each reference is copied by itself', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await open(page, 'ready');
  await button(page, 'Copy the reference HP 62XL').click();
  await expect(main(page).getByText('Copied')).toHaveCount(2);
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe('HP 62XL');
  await expect(button(page, 'Copy the reference HP 62')).toHaveText('Copy');
});

test('a reference read on the cartridge is kept, changed and forgotten', async ({ page }) => {
  await open(page, 'referenceUnknown');
  await button(page, 'Save').click();
  await expect(page.getByRole('alert')).toHaveText('Type at least one reference.');
  await page.getByLabel('Black cartridge').fill(' PG-545 ');
  await page.getByLabel('Black cartridge').press('Enter');
  await expect(button(page, 'Copy the reference PG-545')).toBeVisible();
  await expect(page.getByLabel('Black cartridge')).toHaveCount(0);
  await expect(page.getByLabel('Color cartridge')).toBeVisible();

  await button(page, 'Change these references').click();
  await expect(page.getByLabel('Black cartridge')).toHaveValue('PG-545');
  await page.getByLabel('Black cartridge').fill('');
  await button(page, 'Save').click();
  await expect(button(page, 'Copy the reference PG-545')).toHaveCount(0);
  await expect(main(page)).toContainText('Your printer does not give its references.');
});

test('what is being typed stays there, and in the same place, when the other references are changed', async ({ page }) => {
  await open(page, 'referenceUnknown');
  await page.getByLabel('Color cartridge').fill('CL-546');
  await button(page, 'Save').click();
  await expect(button(page, 'Copy the reference CL-546')).toBeVisible();
  await page.getByLabel('Black cartridge').fill('PG-5');
  await button(page, 'Change these references').click();
  await expect(page.getByLabel('Black cartridge')).toHaveValue('PG-5');
  await expect(main(page).locator('form label')).toHaveText(['Black cartridge', 'Color cartridge']);
  await button(page, 'Cancel').click();
  await expect(page.getByLabel('Black cartridge')).toHaveValue('');
});

test('the former reference is gone as soon as another one is saved', async ({ page }) => {
  await open(page, 'referencesNoted&slowed=printers.buyingGuide&slow=4000');
  await button(page, 'Change these references').click({ timeout: 15_000 });
  await page.getByLabel('Black cartridge').fill('PG-560');
  await button(page, 'Save').click();
  await expect(button(page, 'Copy the reference PG-560')).toBeVisible({ timeout: 2_000 });
  await expect(button(page, 'Copy the reference PG-545')).toHaveCount(0);
});

test('a reference that could not be kept stays typed', async ({ page }) => {
  await open(page, 'referenceHalfKnown');
  await page.getByLabel('Black cartridge').fill('62XL');
  await button(page, 'Save').click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page.getByLabel('Black cartridge')).toHaveValue('62XL');
});

test('the website of the maker is offered only when a reference is missing', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await open(page, 'ready');
  await expect(button(page, 'Copy the reference HP 62XL')).toBeVisible();
  await expect(button(page, /^Search on the/)).toHaveCount(0);

  await open(page, 'siteStuck');
  await button(page, /^Search on the HP website/).click();
  await expect(main(page)).toContainText('Your browser could not be opened.');
  expect(await page.evaluate(() => navigator.clipboard.readText())).not.toContain('HP');
});

test('a printer that did not answer is asked again', async ({ page }) => {
  await open(page, 'referenceUnread');
  await button(page, 'Try again').click();
  await expect(button(page, 'Copy the reference HP 62XL')).toBeVisible();
  await expect(main(page)).not.toContainText('The printer did not answer.');
});

test('the choice of another brand goes back where it was opened', async ({ page }) => {
  await open(page, 'ready');
  await button(page, /^Buying another brand/).click();
  await expect(title(page)).not.toHaveText('Which cartridges to buy');
  await button(page, 'Back').click();
  await expect(title(page)).toHaveText('Which cartridges to buy');
  await button(page, 'Ink and maintenance').click();
  await expect(title(page)).toHaveText('Ink and maintenance');
});
