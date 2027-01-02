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

async function open(page: Page, address = 'printers=ready', texts = ['Ink and maintenance', 'My pages come out wrong']) {
  await page.goto(`/?${address}`);
  await button(page, texts[0]!).click();
  await button(page, new RegExp(`^${texts[1]}`)).click();
  await expect(title(page)).toHaveText(texts[1]!);
}

async function printAndCompare(page: Page) {
  await button(page, 'Print the test page').click();
  await button(page, 'Say what it looks like').click();
  await expect(title(page)).toHaveText('Compare with your sheet');
}

async function cleanOnce(page: Page) {
  await page.getByRole('alertdialog').getByRole('button', { name: 'Clean', exact: true }).click();
  await button(page, 'It is finished').click();
  await expect(title(page)).toHaveText('Cleaning finished');
}

/** Each view, by the buttons that lead to it, in both languages. */
const views: readonly [name: string, address: string, english: readonly string[], french: readonly string[]][] = [
  ['start', 'printers=ready', [], []],
  ['under-way', 'printers=cleaningUnderWay', [], []],
  ['laser', 'printers=tonerLow', [], []],
  ['compare', 'printers=ready', ['Print the test page', 'Say what it looks like'], ['Imprimer la page de test', 'Dire à quoi elle ressemble']],
  ['compare-black', 'printers=blackInk', ['Print the test page', 'Say what it looks like'], ['Imprimer la page de test', 'Dire à quoi elle ressemble']],
  ['whole', 'printers=ready', ['Print the test page', 'Say what it looks like', 'Everything is clean'], ['Imprimer la page de test', 'Dire à quoi elle ressemble', 'Tout est net']],
  ['ask', 'printers=ready', ['White bands'], ['Des bandes blanches']],
  ['cleaning', 'printers=cleaningUnderWay', ['Go on'], ['Reprendre']],
  ['cleaned', 'printers=cleaningUnderWay', ['Go on', 'It is finished'], ['Reprendre', 'C’est terminé']],
  ['rest', 'printers=cleanedTwice', ['White bands'], ['Des bandes blanches']],
  ['reminded', 'printers=cleanedTwice', ['White bands', 'Remind me tomorrow'], ['Des bandes blanches', 'Me le rappeler demain']],
  ['align', 'printers=ready', ['Blurry text'], ['Un texte flou']],
  ['light', 'printers=ready', ['A page that is too light'], ['Une page trop pâle']],
  ['smears', 'printers=ready', ['Spots or smears'], ['Des taches']],
  ['blank', 'printers=ready', ['A completely blank page'], ['Une page toute blanche']],
  ['laser-light', 'printers=tonerLow', ['A page that is too light'], ['Une page trop pâle']],
  ['laser-marks', 'printers=tonerLow', ['The same mark'], ['La même marque']],
  ['laser-powder', 'printers=tonerLow', ['Powder that rubs off'], ['Une poudre']],
  ['laser-blank', 'printers=tonerLow', ['A completely blank page'], ['Une page toute blanche']],
];

for (const [index, locale] of (['en-US', 'fr-FR'] as const).entries()) {
  test.describe(locale, () => {
    test.use({ locale, colorScheme: index === 0 ? 'light' : 'dark' });
    for (const [name, address, ...presses] of views)
      test(name, async ({ page }) => {
        await open(page, address, index === 0 ? undefined : ['Encre et entretien', 'Mes pages sortent mal']);
        for (const press of presses[index]!) await button(page, new RegExp(`^${press}`)).click();
        await expectNothingCut(page);
        await expectAccessible(page);
        await capture(page, `wrong-${name}-${locale}`);
      });
  });
}

test('missing lines lead to a cleaning, which is measured, then checked', async ({ page }) => {
  await open(page);
  await printAndCompare(page);
  await button(page, /^Lines are missing/).click();
  await expect(page.getByRole('alertdialog')).toContainText('It draws from all the cartridges.');
  await cleanOnce(page);
  await expect(main(page)).toContainText('From 80% to 78%');
  await expect(main(page)).toContainText('2 points');
  await expect(main(page)).toContainText('No visible change');
  await printAndCompare(page);
});

test('after two cleanings, waiting comes first', async ({ page }) => {
  await open(page);
  await button(page, /^White bands/).click();
  await cleanOnce(page);
  await button(page, 'My pages come out wrong').click();
  await button(page, /^White bands/).click();
  await cleanOnce(page);
  await printAndCompare(page);
  await button(page, /^Lines are missing/).click();
  await expect(title(page)).toHaveText('Better wait until tomorrow');
  await button(page, 'Clean anyway').click();
  await expect(page.getByRole('alertdialog')).toBeVisible();
});

test('nothing starts when the question is refused', async ({ page }) => {
  await open(page);
  await button(page, /^White bands/).click();
  await button(page, 'Cancel').click();
  await expect(title(page)).toHaveText('My pages come out wrong');
  await expect(main(page)).not.toContainText('Did you start a cleaning?');
});

test('a cleaning that was not done is not counted', async ({ page }) => {
  await open(page, 'printers=cleaningUnderWay');
  await button(page, 'Go on').click();
  await button(page, 'I did not clean').click();
  await expect(title(page)).toHaveText('My pages come out wrong');
  await expect(main(page)).not.toContainText('Did you start a cleaning?');
});

test('a printer that does not give its levels: it is said', async ({ page }) => {
  await open(page, 'printers=cleaningUnmeasured');
  await button(page, /^White bands/).click();
  await cleanOnce(page);
  await expect(main(page)).toContainText('we cannot say');
});

test('a cleaning that cannot be noted is not started', async ({ page }) => {
  await open(page, 'printers=upkeepNotSaved');
  await button(page, /^White bands/).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Clean', exact: true }).click();
  await expect(main(page).getByRole('alert')).toBeVisible();
  await expect(title(page)).toHaveText('My pages come out wrong');
});

test('without paper, the test page waits for a decision', async ({ page }) => {
  await open(page, 'printers=ready&print=noPaper');
  await button(page, 'Print the test page').click();
  await button(page, 'Print anyway').click();
  await expect(button(page, 'Say what it looks like')).toBeVisible();
});

test('a test page that failed does not ask what it looks like', async ({ page }) => {
  await open(page, 'printers=ready&print=lost');
  await button(page, 'Print the test page').click();
  await button(page, 'Close').click();
  await expect(button(page, 'Print the test page')).toBeVisible();
});

test('the test page is found again when the screen is opened again', async ({ page }) => {
  await open(page, 'printers=ready&print=sending');
  await button(page, 'Print the test page').click();
  await expect(main(page)).toContainText('HP Officejet 5740');
  await button(page, 'Ink and maintenance').click();
  await button(page, /^My pages come out wrong/).click();
  await expect(button(page, 'Print the test page')).toBeHidden();
});

test('after a laser test page, back to what is seen', async ({ page }) => {
  await open(page, 'printers=tonerLow');
  await expect(main(page)).toContainText('no print heads to clean');
  await button(page, 'Print the test page').click();
  await button(page, 'Say what it looks like').click();
  await expect(title(page)).toHaveText('My pages come out wrong');
});

test('the reminder of the day after leads to the test page, once', async ({ page }) => {
  await page.goto('/?printers=testPageDue');
  await expect(main(page)).toContainText('Time for a test page');
  await capture(page, 'wrong-reminder');
  await button(page, 'See how').click();
  await expect(title(page)).toHaveText('My pages come out wrong');
  await button(page, 'Ink and maintenance').click();
  await button(page, 'Back').click();
  await expect(main(page)).not.toContainText('Time for a test page');
});

test('a printer with black only is not asked about colors', async ({ page }) => {
  await open(page, 'printers=blackInk');
  await printAndCompare(page);
  await expect(main(page)).not.toContainText('The letters name the inks');
  await expect(main(page).locator('.test-page').first().locator('text')).toHaveText(['K']);
});

test('the levels take their time: it is said, and the user who goes elsewhere stays there', async ({ page }) => {
  await open(page, 'printers=ready&slow=1500&slowed=upkeep.beginCleaning');
  await button(page, /^White bands/).click();
  await page.getByRole('alertdialog').getByRole('button', { name: 'Clean', exact: true }).click();
  await expect(main(page)).toContainText('Checking…');
  await button(page, /^Spots or smears/).click();
  await expect(title(page)).toHaveText('Spots or smears');
  await page.waitForTimeout(2000);
  await expect(title(page)).toHaveText('Spots or smears');
  await button(page, 'My pages come out wrong').click();
  await expect(button(page, 'Go on')).toBeVisible();
});

test('the test page leaves the open document alone', async ({ page }) => {
  await page.goto('/?printers=ready');
  await button(page, 'Print').first().click();
  await button(page, 'Choose a file').click();
  const navigation = page.getByRole('navigation');
  await page.locator('.print-start').click();
  await button(page, 'Print something else').waitFor();
  await navigation.getByRole('button', { name: 'Printer', exact: true }).click();
  await button(page, 'Ink and maintenance').click();
  await button(page, /^My pages come out wrong/).click();
  // The print of the document is over: the test page takes its place.
  await button(page, 'Print the test page').click();
  await button(page, 'Say what it looks like').waitFor();
  await navigation.getByRole('button', { name: 'Print', exact: true }).click();
  await button(page, 'Print something else').click();
  await expect(page.locator('.print-start')).toBeVisible();
});
