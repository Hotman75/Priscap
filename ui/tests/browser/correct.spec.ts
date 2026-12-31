import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const field = (page: Page) => page.locator('.word-field input');
const words = (page: Page) => page.locator('.word');

/** Up to the words of the first page. */
async function open(page: Page, screen: 'scan' | 'copy') {
  // From the feeder, a copy is printed at once.
  await page.goto(`/?printers=ready${screen === 'scan' ? '&scan=feeder' : ''}`);
  await page.locator('.top-bar-tab').nth(screen === 'scan' ? 1 : 2).click();
  await expect(page.locator('.print-start')).toBeEnabled();
  await page.locator('.print-start').click();
  await page.locator('.correct-way').click({ timeout: 15_000 });
  await expect(words(page).first()).toBeVisible();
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
    test('every state of a correction', async ({ page }) => {
      test.slow();
      const look = (name: string) => check(page, `correct-${name}-${colorScheme}-${locale}`);
      await open(page, 'scan');
      await look('words');
      await button(page, 'Paul').click();
      await expect(field(page)).toBeFocused();
      await look('writing');
      await field(page).fill('a much longer text than the room');
      await field(page).press('Enter');
      await expect(page.locator('.message-banner')).toBeVisible();
      await look('tight');
    });
    });
  }
}

test('a word is written again, undone, and compared with the scan', async ({ page }) => {
  await open(page, 'scan');
  await button(page, 'Paul').click();
  await field(page).fill('Anna');
  await field(page).press('Enter');
  await expect(page.getByText('1 word corrected')).toBeVisible();
  await expect(button(page, 'Anna')).toBeFocused();

  const before = page.locator('.correct .preview .button[aria-pressed]');
  await before.click();
  await expect(before).toHaveAttribute('aria-pressed', 'true');
  await expect(words(page)).toHaveCount(0);
  await before.click();

  await page.keyboard.press('Control+z');
  await expect(button(page, 'Paul')).toBeVisible();
  await expect(page.getByText('Click a word to correct it.')).toBeVisible();
});

test('the arrows go from word to word, Escape gives the word back', async ({ page }) => {
  await open(page, 'scan');
  await words(page).first().focus();
  await page.keyboard.press('ArrowRight');
  await expect(words(page).nth(1)).toBeFocused();
  await page.keyboard.press('Enter');
  await field(page).fill('something else');
  await page.keyboard.press('Escape');
  await expect(field(page)).toHaveCount(0);
  await expect(words(page).nth(1)).toBeFocused();
  await expect(page.getByText('Click a word to correct it.')).toBeVisible();
});

test('what was typed is laid before going to another word, or back', async ({ page }) => {
  await open(page, 'scan');
  await button(page, 'Paul').click();
  await field(page).fill('Anna');
  await button(page, 'Monday').click();
  await expect(field(page)).toHaveValue('Monday');
  await field(page).fill('Friday');
  await button(page, 'Back to the scan').click();
  await expect(page.locator('.save-panel, .print-start').first()).toBeVisible();
  await page.locator('.correct-way').click();
  await expect(button(page, 'Anna')).toBeVisible();
  await expect(button(page, 'Friday')).toBeVisible();
  await expect(page.getByText('2 words corrected')).toBeVisible();
});

test('a word that could not be written stays open, with the reason', async ({ page }) => {
  await open(page, 'scan');
  await button(page, 'Paul').click();
  await field(page).fill('???');
  await field(page).press('Enter');
  await expect(page.locator('.message-blocked')).toBeVisible();
  await expect(field(page)).toHaveValue('???');
  await button(page, 'Back to the scan').click();
  await expect(field(page)).toBeVisible();
});

test('a corrected scan is saved, a corrected copy is printed', async ({ page }) => {
  await open(page, 'scan');
  await button(page, 'Paul').click();
  await field(page).fill('Anna');
  await page.locator('.correct > header > .button-main').click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByRole('radio', { name: 'PDF' })).toBeFocused();
  await dialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByText('1 word corrected')).toBeVisible();

  await page.locator('.correct > header > .button-main').click();
  await dialog.getByRole('radio', { name: 'Picture' }).check();
  await dialog.getByRole('combobox').selectOption('png');
  // Passing by another kind keeps it, and says what that one leaves out.
  await dialog.getByRole('radio', { name: 'Word' }).check();
  await expect(dialog.getByText('Only the text read on the pages')).toBeVisible();
  await dialog.getByRole('radio', { name: 'Picture' }).check();
  await expect(dialog.getByRole('combobox')).toHaveValue('png');
  // Zoomed in, the buttons are still within reach.
  await page.setViewportSize({ width: 480, height: 320 });
  await dialog.getByRole('button', { name: 'Save' }).scrollIntoViewIfNeeded();
  await expect(dialog.getByRole('button', { name: 'Save' })).toBeInViewport();
  await page.setViewportSize({ width: 960, height: 640 });
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(page.locator('.message-ok')).toBeVisible();

  await open(page, 'copy');
  await button(page, 'Paul').click();
  await field(page).fill('Anna');
  await page.locator('.correct > header > .button-main').click();
  await expect(page.locator('.correct')).toHaveCount(0);
  await expect(page.locator('.run')).toBeVisible();
});

for (const locale of ['en-US', 'fr-FR']) {
  for (const colorScheme of ['light', 'dark'] as const) {
    test.describe(`the kinds of file, ${locale}, ${colorScheme}`, () => {
      test.use({ locale, colorScheme });
      test('are read whole', async ({ page }) => {
        test.slow();
        await open(page, 'scan');
        await expect(words(page).first()).toBeVisible();
        await page.locator('.correct > header > .button-main').click();
        await expect(page.getByRole('dialog')).toBeVisible();
        await page.getByRole('dialog').locator('[value="word"]').check();
        await check(page, `save-as-${colorScheme}-${locale}`);
        await page.getByRole('dialog').locator('[value="web"]').check();
        await expect(page.getByRole('dialog').getByLabel('Format', { exact: true })).toHaveCount(0);
        await check(page, `save-as-web-${colorScheme}-${locale}`);
        await page.locator('.save-as input[value=sheet]').check();
        await check(page, `save-as-sheet-${colorScheme}-${locale}`);
      });
    });
  }
}

/** Up to the settings of an open document. */
async function openFile(page: Page, scenario = '') {
  await page.goto(`/?printers=ready${scenario}`);
  await page.locator('.top-bar-tab', { hasText: /^(Print|Imprimer)$/ }).click();
  await page.locator('.print-drop .button-main').click();
  await expect(page.locator('.print-start')).toBeEnabled();
}

async function correctPaul(page: Page) {
  await expect(words(page).first()).toBeVisible();
  await button(page, 'Paul').click();
  await field(page).fill('Anna');
  await field(page).press('Enter');
  await expect(page.getByText('1 word corrected')).toBeVisible();
}

test('a document is corrected before it is printed, and its settings stay', async ({ page }) => {
  await openFile(page);
  await page.getByRole('button', { name: /^More: / }).first().click();
  const sheets = await page.locator('.print-panel footer p').textContent();
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await check(page, 'correct-print');
  await button(page, 'Back to settings').click();
  await expect(page.locator('.print-start')).toBeEnabled();
  await expect(page.locator('.print-panel footer p')).toHaveText(sheets!);
  await page.locator('.correct-way').click();
  await expect(button(page, 'Anna')).toBeVisible();
  await expect(page.getByText('1 word corrected')).toBeVisible();
  await page.locator('.correct > header > .button-main').click();
  await expect(page.locator('.run')).toBeVisible();
});

test('a corrected document is printed right from its words', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await page.locator('.correct > header > .button-main').click();
  await expect(page.locator('.run')).toBeVisible();
});

for (const [locale, copy, cancel] of [['en-US', 'Correct a copy', 'Cancel'], ['fr-FR', 'Corriger une copie', 'Annuler']] as const) {
  test.describe(locale, () => {
    test.use({ locale });
    test('a signed document is only corrected once the user knows what it does', async ({ page }) => {
      await openFile(page, '&print=signed');
      const notice = page.locator('.message', { has: button(page, copy) });
      await page.locator('.correct-way').click();
      await expect(notice).toBeVisible();
      await check(page, `correct-signed-${locale}`);
      await button(page, cancel).click();
      await expect(notice).toHaveCount(0);
      await page.locator('.correct-way').click();
      await button(page, copy).click();
      await expect(words(page).first()).toBeVisible();
    });
  });
}

test('a word without any text goes away, and the keyboard goes to its neighbor', async ({ page }) => {
  await open(page, 'scan');
  const count = await words(page).count();
  await button(page, 'Paul').click();
  await field(page).fill('');
  await field(page).press('Enter');
  await expect(button(page, 'Paul')).toHaveCount(0);
  await expect(words(page)).toHaveCount(count - 1);
  await expect(page.locator('.word:focus')).toHaveCount(1);
  await button(page, 'Undo: correction').click();
  await expect(button(page, 'Paul')).toBeVisible();
});

test('the pages chosen for a document stay chosen once it is corrected', async ({ page }) => {
  await openFile(page);
  await page.getByLabel('Pages', { exact: true }).fill('2-3');
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await button(page, 'Back to settings').click();
  await expect(page.locator('.print-start')).toBeEnabled();
  await expect(page.getByLabel('Pages', { exact: true })).toHaveValue('2-3');
});

test('corrected pages that could not be made say so, with a way out', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await expect(words(page).first()).toBeVisible();
  await button(page, 'Paul').click();
  await field(page).fill('!!!');
  await field(page).press('Enter');
  await expect(page.getByText('1 word corrected')).toBeVisible();
  await button(page, 'Back to settings').click();
  await expect(page.locator('.message-blocked')).toBeVisible();
  await expect(words(page).first()).toBeVisible();
  await check(page, 'correct-unmade');
  await button(page, 'Go back without the corrections').click();
  await expect(page.locator('.print-start')).toBeEnabled();
});

test('corrections never go away without a word, until they are printed', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await button(page, 'Back to settings').click();
  await expect(page.locator('.print-start')).toBeEnabled();
  const close = button(page, 'Close this file');
  await close.click();
  await expect(page.getByRole('alertdialog')).toBeVisible();
  await check(page, 'correct-discard');
  await button(page, 'Keep them').click();
  await expect(page.getByRole('alertdialog')).toHaveCount(0);
  await expect(page.locator('.print-start')).toBeEnabled();
  await close.click();
  await button(page, 'Lose them').click();
  await expect(page.locator('.print-drop')).toBeVisible();
});

test('a corrected document that was printed closes without a question', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await page.locator('.correct > header > .button-main').click();
  await expect(page.locator('.run .message-ok, .run-done, .message-ok').first()).toBeVisible({ timeout: 20_000 });
  await button(page, 'Print something else').click();
  await expect(page.getByRole('alertdialog')).toHaveCount(0);
  await expect(page.locator('.print-drop')).toBeVisible();
});

test('the keyboard goes back to the word when the core takes its time', async ({ page }) => {
  await openFile(page, '&slow=200');
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await expect(button(page, 'Anna')).toBeFocused();
});

test('nothing changes while the corrected pages are being made', async ({ page }) => {
  await openFile(page, '&slow=4000&slowed=pages.toPrint');
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await button(page, 'Back to settings').click();
  await expect(page.getByText('Preparing the corrected pages…')).toBeVisible();
  await button(page, 'Anna').click();
  await expect(page.locator('.correct > header > .button-main')).toBeDisabled();
  await expect(button(page, 'Undo: correction')).toHaveAttribute('aria-disabled', 'true');
  await expect(field(page)).toHaveCount(0);
  await expect(page.locator('.print-start')).toBeEnabled();
});

test('corrections left on purpose are not asked about again', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await expect(words(page).first()).toBeVisible();
  await button(page, 'Paul').click();
  await field(page).fill('!!!');
  await field(page).press('Enter');
  await expect(page.getByText('1 word corrected')).toBeVisible();
  await button(page, 'Back to settings').click();
  await button(page, 'Go back without the corrections').click();
  await expect(page.locator('.print-start')).toBeEnabled();
  await expect(page.locator('.message-blocked')).toHaveCount(0);
  await button(page, 'Close this file').click();
  await expect(page.locator('.print-drop')).toBeVisible();
  await expect(page.getByRole('alertdialog')).toHaveCount(0);
});

test('closing a corrected document that is still being printed says so', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await page.locator('.correct > header > .button-main').click();
  await expect(page.locator('.run')).toBeVisible();
  await button(page, 'Close this file').click();
  await expect(page.getByRole('alertdialog')).toContainText('still being printed');
  await button(page, 'Keep them').click();
  await expect(page.locator('.run')).toBeVisible();
});

test('what was typed is on the page after a visit to another tab', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await button(page, 'Paul').click();
  await field(page).fill('Anna');
  await page.locator('.top-bar-tab').nth(1).click();
  await page.locator('.top-bar-tab', { hasText: /^Print$/ }).click();
  await expect(button(page, 'Anna')).toBeVisible();
  await expect(page.getByText('1 word corrected')).toBeVisible();
});

test('corrections kept in the document are still asked about once later ones are given up', async ({ page }) => {
  await openFile(page);
  await page.locator('.correct-way').click();
  await correctPaul(page);
  await button(page, 'Back to settings').click();
  await expect(page.locator('.print-start')).toBeEnabled();
  await page.locator('.correct-way').click();
  await button(page, 'Martin').click();
  await field(page).fill('!!!');
  await field(page).press('Enter');
  await expect(page.getByText('2 words corrected')).toBeVisible();
  await button(page, 'Back to settings').click();
  await button(page, 'Go back without the corrections').click();
  await button(page, 'Close this file').click();
  await expect(page.getByRole('alertdialog')).toBeVisible();
});
