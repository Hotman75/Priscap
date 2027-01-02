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

async function open(page: Page, scenario: string, link: RegExp, upkeep = 'Ink and maintenance') {
  await page.goto(`/?printers=${scenario}`);
  await button(page, upkeep).click();
  await button(page, link).click();
}

const flagged = [/^Cartridge from another brand/, /^Cartouche d’une autre marque/] as const;
const refused = [/^Cartridge refused/, /^Cartouche refusée/] as const;
const refilled = [/^Refilled cartridge/, /^Cartouche rechargée/] as const;
const alone = [/^Print with one cartridge/, /^Imprimer avec une seule cartouche/] as const;
const toner = [/^Toner empty/, /^Toner vide/] as const;

const screens = [
  ['ready', flagged, 'you can usually keep printing'],
  ['ready', refused, 'A printer may refuse a cartridge.'],
  ['cartridgeRefused', refused, 'missing or not recognized'],
  ['ready', refilled, 'about 200 pages'],
  ['refillUnknown', refilled, 'The level of the black cartridge is unknown.'],
  ['refillFollowed', refilled, 'About 140 pages left'],
  ['refillEnding', refilled, 'About 20 pages left'],
  ['refillLost', refilled, 'The pages since the refill cannot be counted'],
  ['refillNew', refilled, 'does not yet know how many a full cartridge makes'],
  ['refillUncounted', refilled, 'We could not find out how many pages this printer printed.'],
  ['refillSilent', refilled, 'The printer does not answer.'],
  ['levelsUnknown', refilled, 'The printer does not say enough about its cartridges to follow them.'],
  ['colorEmpty', alone, 'The color cartridge is empty.'],
  ['tonerEmpty', toner, 'Brother provides a “Continue” mode'],
  ['tonerLow', toner, 'if it is offered'],
] as const;

for (const [index, locale] of (['en-US', 'fr-FR'] as const).entries()) {
  test.describe(locale, () => {
    test.use({ locale, colorScheme: index === 0 ? 'light' : 'dark' });
    for (const [scenario, links, expected] of screens)
      test(`${links[0].source.slice(1)}, ${scenario}`, async ({ page }) => {
        await open(page, scenario, links[index]!, ['Ink and maintenance', 'Encre et entretien'][index]);
        await expect(title(page)).toHaveText(links[index]!);
        await expect(main(page)).not.toContainText(/Asking the printer|Nous demandons/);
        if (index === 0) await expect(main(page)).toContainText(expected);
        await expectNothingCut(page);
        await expectAccessible(page);
        await capture(page, `trouble-${scenario}-${links[0].source.slice(1, 12).replace(/\W/g, '')}-${locale}`);
      });
  });
}

test('the message for the seller names the model, and nothing else of the printer', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await open(page, 'cartridgeRefused', refused[0]);
  await button(page, 'Copy the message').click();
  await expect(main(page).getByText('Copied').first()).toBeVisible();
  const copied = await page.evaluate(() => navigator.clipboard.readText());
  expect(copied).toMatch(/^Hello, my .+ printer refuses the cartridge/);
  expect(copied).not.toMatch(/\d+\.\d+\.\d+|\[/);
  await expect(main(page)).toContainText(copied);
});

test('a refill is counted from its day, then forgotten', async ({ page }) => {
  await open(page, 'refillUnknown', refilled[0]);
  const black = page.locator('section', { has: page.getByRole('heading', { name: 'Black cartridge' }) });
  await black.getByRole('button', { name: 'I have just refilled it' }).click();
  await expect(black).toContainText('About 200 pages left');
  await expect(black).toContainText('Refilled on January 2');
  await expect(main(page)).not.toContainText('The level of the black cartridge is unknown.');
  await black.getByRole('button', { name: 'Stop estimating' }).click();
  await expect(black.getByRole('button', { name: 'I have just refilled it' })).toBeVisible();
});

test('a refill that could not be kept says so', async ({ page }) => {
  await open(page, 'refillNew', refilled[0]);
  await button(page, 'I have just refilled it').first().click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(button(page, 'Stop estimating')).toHaveCount(0);
});

test('the home screen warns before a refilled cartridge runs out, until it is read', async ({ page }) => {
  await page.goto('/?printers=refillEnding');
  await expect(main(page)).toContainText('A refilled cartridge is probably almost empty');
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'trouble-home-ending');
  await button(page, 'See the estimate').click();
  await expect(title(page)).toHaveText('Refilled cartridge');
  await page.goto('/?printers=refillEnding');
  await button(page, 'Got it').click();
  await expect(main(page)).not.toContainText('A refilled cartridge is probably almost empty');
  await button(page, 'Ink and maintenance').click();
  await button(page, 'Printer').first().click();
  await expect(main(page)).not.toContainText('A refilled cartridge is probably almost empty');
});

for (const [scenario, expected] of [
  ['cartridgeRefused', 'Cartridge refused'],
  ['colorEmpty', 'Print with one cartridge'],
  ['tonerEmpty', 'Toner empty: keep going a little'],
] as const)
  test(`the home screen leads to what helps, ${scenario}`, async ({ page }) => {
    await page.goto(`/?printers=${scenario}`);
    await expect(button(page, 'See how').first()).toBeVisible();
    await capture(page, `trouble-home-${scenario}`);
    await button(page, 'See how').first().click();
    await expect(title(page)).toHaveText(expected);
  });

test('what to buy goes back to the screen that led there', async ({ page }) => {
  await open(page, 'colorEmpty', alone[0]);
  await button(page, /cartridges to buy/i).click();
  await button(page, 'Back').click();
  await expect(title(page)).toHaveText('Print with one cartridge');
});

test('the choice of cartridges goes back to the notice that led there', async ({ page }) => {
  await open(page, 'ready', flagged[0]);
  await button(page, /^Keep/).click();
  await button(page, 'Back').click();
  await expect(title(page)).toHaveText('Cartridge from another brand');
});
