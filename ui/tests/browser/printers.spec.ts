import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

const title = (page: Page) => page.getByRole('heading', { level: 1 });
const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });

/** The screen as it is, for a person to look at. */
async function capture(page: Page, name: string) {
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/${name}.png` });
}

const states = {
  ready: 'Your HP Officejet 5740 is ready.',
  inkLow: 'Your HP Officejet 5740 is ready.',
  inkToConfirm: 'The printer is waiting for your OK. Cartridge almost empty: color.',
  inkToContinue: 'The printer is waiting for your OK. Cartridge almost empty: color.',
  refusing: 'Your HP Officejet 5740 is refusing documents.',
  photoTrayEmpty: 'Your HP Officejet 5740 is ready.',
  paperEmpty: 'It can’t find any paper.',
  unreachable: 'Your HP Officejet 5740 is not responding.',
  fourInks: 'Your Brother HL-L2350DW is ready.',
  moved: 'Your HP Officejet 5740 is ready.',
  longPause: 'Your HP Officejet 5740 is ready.',
  unknownMessage: 'Your printer needs something.',
  longMessage: 'Your printer needs something.',
};

for (const [scenario, expected] of Object.entries(states)) {
  for (const colorScheme of ['light', 'dark'] as const) {
    test(`home, ${scenario}, ${colorScheme}`, async ({ page }) => {
      await page.emulateMedia({ colorScheme });
      await page.goto(`/?printers=${scenario}`);
      await expect(title(page)).toHaveText(expected);
      if (scenario === 'moved') await expect(page.getByText('We found it again.')).toBeVisible();
      if (scenario === 'inkLow') await expect(page.locator('.home-printer')).toContainText('A cartridge is almost empty: color.');
      await expectNothingCut(page);
      await expectAccessible(page);
      await capture(page, `home-${scenario}-${colorScheme}`);
    });
  }
}

test('paper that was added is looked for, and the printer goes on', async ({ page }) => {
  await page.goto('/?printers=paperAdded');
  await expect(button(page, 'Check again')).toHaveCount(0);
  await button(page, 'I added paper').click();
  await expect(page.getByText('The printer doesn’t see the paper yet.')).toBeVisible();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'home-paper-not-seen');
  await button(page, 'I added paper').click();
  await expect(page.getByText('It’s going again.')).toBeVisible();
  await expect(page.getByText('The printer doesn’t see the paper yet.')).toHaveCount(0);
  await expect(button(page, 'I added paper')).toHaveCount(0);
  await button(page, 'Got it').click();
  await expect(page.getByText('It’s going again.')).toHaveCount(0);
});

test('a printer that waits for a yes goes on from here, and says so', async ({ page }) => {
  await page.goto('/?printers=inkToContinue');
  await expect(button(page, 'Check again')).toHaveCount(0);
  await button(page, 'Continue').click();
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
  await expect(page.getByText('It’s going again.')).toBeVisible();
  await expectAccessible(page);
  await button(page, 'Got it').first().click();
  await expect(page.getByText('It’s going again.')).toHaveCount(0);
  await button(page, 'What the app has sent').click();
  await expect(page.locator('.row')).toContainText(['Accepted by the printer, checked']);
});

test('a yes that was not enough is told, with what to do', async ({ page }) => {
  await page.clock.install();
  await page.goto('/?printers=inkStuck');
  await button(page, 'Continue').click();
  await expect(page.getByText('Confirm on the printer’s own screen.')).toBeVisible();
  await expect(page.getByText('It’s going again.')).toHaveCount(0);
  await expect(button(page, 'Continue')).toBeEnabled();
  // Confirmed on the printer itself: what failed is forgotten.
  await page.clock.runFor(5000);
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
  await expect(page.getByText('Confirm on the printer’s own screen.')).toHaveCount(0);
});

for (const [locale, name, copy, copied] of [['en-US', 'What the app has sent', 'Copy the list', 'Copied'], ['fr-FR', 'Ce que l’application a envoyé', 'Copier la liste', 'Copié']] as const) {
  test.describe(name, () => {
    test.use({ locale, colorScheme: locale === 'en-US' ? 'light' : 'dark', permissions: ['clipboard-read', 'clipboard-write'] });
    test('each action is listed with what came of it, and can be copied', async ({ page }) => {
      await page.goto('/?printers=sentActions');
      await button(page, name).click();
      await expect(title(page)).toHaveText(name);
      await expect(page.locator('.row')).toHaveCount(4);
      await expectNothingCut(page);
      await expectAccessible(page);
      await capture(page, `sent-${locale}`);
      await button(page, copy).click();
      await expect(button(page, copied)).toBeVisible();
      expect((await page.evaluate(() => navigator.clipboard.readText())).split('\n')).toHaveLength(4);
    });
  });
}

for (const [locale, open, name, copy, copied, back] of [
  ['en-US', 'What to do', 'Your printer needs something', 'Copy the message', 'Copied', 'Back'],
  ['fr-FR', 'Que faire ?', 'Votre imprimante demande quelque chose', 'Copier le message', 'Copié', 'Retour'],
] as const) {
  test.describe(name, () => {
    test.use({ locale, colorScheme: locale === 'en-US' ? 'light' : 'dark', permissions: ['clipboard-read', 'clipboard-write'] });
    test('a message that the app does not know is shown as it is, with what to try', async ({ page }) => {
      await page.goto('/?printers=unknownMessage');
      await button(page, open).click();
      await expect(title(page)).toHaveText(name);
      await expect(page.locator('.message')).toContainText('Waste ink pad near end of life');
      await expect(page.locator('.row')).toHaveCount(2);
      await expectNothingCut(page);
      await expectAccessible(page);
      await capture(page, `unknown-message-${locale}`);
      await button(page, copy).click();
      await expect(button(page, copied)).toBeVisible();
      expect(await page.evaluate(() => navigator.clipboard.readText())).toBe('Waste ink pad near end of life');
      await button(page, back).click();
      await expect(button(page, open)).toBeVisible();
    });
  });
}

test('a message without any space stays inside its page', async ({ page }) => {
  await page.goto('/?printers=longMessage');
  await button(page, 'What to do').click();
  await expect(page.locator('.message')).toContainText('0123456789');
  await expectNothingCut(page);
});

test('without anything sent, the list is not offered', async ({ page }) => {
  await page.goto('/?printers=ready');
  await expect(button(page, 'Ink and maintenance')).toBeVisible();
  await expect(button(page, 'What the app has sent')).toHaveCount(0);
});

test('without an offer to go on, there is no such button', async ({ page }) => {
  await page.goto('/?printers=inkToConfirm');
  await expect(button(page, 'Check again')).toBeVisible();
  await expect(button(page, 'Continue')).toHaveCount(0);
});

const upkeep = {
  ready: 'Share of all the ink drops counted by the printer itself.',
  inkCauses: 'Do not go more than 10 days without printing.',
  inkTurnedOn: 'Leave the printer on standby instead of switching it off.',
  levelsUnknown: 'This printer does not give its levels.',
  countersSilent: 'The printer did not answer.',
  fourInks: 'Toner does not dry',
  levelsWatched: 'About 18 more days to know.',
  levelsEarly: 'The levels have not dropped enough yet',
  levelsCompared: 'at least this share of the drop in ink level came while no page was printed',
  unreachable: 'Your HP Officejet 5740 is not responding.',
};

for (const [locale, name] of [['en-US', 'Ink and maintenance'], ['fr-FR', 'Encre et entretien']] as const) {
  test.describe(name, () => {
    test.use({ locale, colorScheme: locale === 'en-US' ? 'light' : 'dark' });
    for (const [scenario, expected] of Object.entries(upkeep)) {
      test(scenario, async ({ page }) => {
        await page.goto(`/?printers=${scenario}`);
        await button(page, name).click();
        await expect(title(page)).toHaveText(name);
        if (locale === 'en-US') await expect(page.locator('main')).toContainText(expected);
        // Only ink dries.
        await expect(page.locator('.ink-advice')).toHaveCount(['ready', 'inkCauses', 'inkTurnedOn', 'countersSilent', 'unreachable', 'levelsWatched', 'levelsEarly', 'levelsCompared'].includes(scenario) ? 1 : 0);
        await expectNothingCut(page);
        await expectAccessible(page);
        await capture(page, `maintenance-${scenario}-${locale}`);
      });
    }
  });
}

const inkOfPrints = {
  ready: ['12 pages', '81%', 'One print could not be measured.'],
  printsNone: ['No print measured yet.'],
  printsMeasuring: ['Measuring your last print.'],
  printsUncounted: [],
};

for (const [locale, name, prints] of [['en-US', 'Ink and maintenance', 'Ink of your prints'], ['fr-FR', 'Encre et entretien', 'Encre de vos impressions']] as const) {
  test.describe(prints, () => {
    test.use({ locale, colorScheme: locale === 'en-US' ? 'light' : 'dark' });
    for (const [scenario, expected] of Object.entries(inkOfPrints)) {
      test(scenario, async ({ page }) => {
        await page.goto(`/?printers=${scenario}`);
        await button(page, name).click();
        if (scenario === 'printsUncounted') {
          await expect(page.locator('.ink-shares').first()).toBeVisible();
          await expect(button(page, prints)).toHaveCount(0);
          return;
        }
        await button(page, prints).click();
        await expect(title(page)).toHaveText(prints);
        if (locale === 'en-US') for (const text of expected) await expect(page.locator('main')).toContainText(text);
        await expect(page.locator('.ink-print')).toHaveCount(scenario === 'ready' ? 3 : 0);
        await expectNothingCut(page);
        await expectAccessible(page);
        await capture(page, `ink-prints-${scenario}-${locale}`);
        await button(page, name).click();
        await expect(title(page)).toHaveText(name);
      });
    }
  });
}

test('the ink of the prints can be seen while the printer is off', async ({ page }) => {
  await page.goto('/?printers=unreachable');
  await button(page, 'Ink and maintenance').click();
  await button(page, 'Ink of your prints').click();
  await expect(page.locator('.ink-print')).toHaveCount(3);
});

test('the price of a cartridge gives the cost of a page', async ({ page }) => {
  await page.goto('/?printers=ready');
  await button(page, 'Ink and maintenance').click();
  const costs = page.locator('.ink-costs > li');
  await expect(costs.nth(1)).toContainText('About €0.10 per page');
  await expect(costs.first()).not.toContainText('per page');
  const field = page.getByLabel('Price of your cartridge: Color');
  await field.fill('free');
  await field.press('Enter');
  await expect(page.getByRole('alert')).toHaveText('Type a price, such as €20.00.');
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'maintenance-price-invalid');
  await field.fill('27,50');
  await field.press('Enter');
  await expect(field).toHaveValue('€27.50');
  await expect(costs.first()).toContainText('About €0.25 per page');
  await expect(page.getByRole('alert')).toHaveCount(0);
  // Leaving the field is enough, and an empty one forgets the price.
  await field.fill('');
  await field.blur();
  await expect(costs.first()).not.toContainText('per page');
});

test('the reference of a cartridge that gets low can be copied', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto('/?printers=inkLow');
  await button(page, 'Ink and maintenance').click();
  const plan = page.locator('.message', { hasText: 'Plan for' });
  await expect(plan).toContainText('Plan for a new cartridge: color.');
  await expect(plan).toContainText('Reference to ask for: HP 62.');
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'maintenance-reference');
  await button(page, 'Copy the reference').click();
  await expect(button(page, 'Copied')).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe('HP 62');
  await expect(button(page, 'Copy the reference')).toBeVisible();
});

test('a reference that the printer does not give is not invented', async ({ page }) => {
  await page.goto('/?printers=referenceUnknown');
  await button(page, 'Ink and maintenance').click();
  const plan = page.locator('.message', { hasText: 'Plan for' });
  await expect(plan).toContainText('Plan for a new cartridge: color.');
  await expect(plan).toContainText('does not give its reference');
  await expect(button(page, 'Copy the reference')).toHaveCount(0);
  await expectNothingCut(page);
});

test('each reference goes with its cartridge, on the screen as in what is copied', async ({ page, context }) => {
  const plan = page.locator('.message', { hasText: 'Plan for' });
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto('/?printers=referencesKnown');
  await button(page, 'Ink and maintenance').click();
  await expect(plan).toContainText('Plan for new cartridges: black, color.');
  await expect(plan).toContainText('Black: HP 62XL. Color: HP 62.');
  await button(page, 'Copy the references').click();
  await expect(button(page, 'Copied')).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe('Black: HP 62XL, Color: HP 62');
  await expectNothingCut(page);
  await capture(page, 'references');

  await page.goto('/?printers=referenceHalfKnown');
  await button(page, 'Ink and maintenance').click();
  await expect(plan).toContainText('Color: HP 62. Not given by the printer: black.');
  await expectNothingCut(page);
});

test('a reference that could not be read can be asked again, and a copy that fails is told', async ({ page }) => {
  const plan = page.locator('.message', { hasText: 'Plan for' });
  await page.goto('/?printers=referenceUnread');
  await button(page, 'Ink and maintenance').click();
  await expect(plan).toContainText('The printer did not answer.');
  await button(page, 'Try again').click();
  await expect(plan).toContainText('Reference to ask for: HP 62.');
  await page.evaluate(() => (navigator.clipboard.writeText = () => Promise.reject(new Error('refused'))));
  await button(page, 'Copy the reference').click();
  await expect(plan).toContainText('It could not be copied');
  await expect(page.getByRole('status').filter({ hasText: 'It could not be copied' })).toHaveCount(1);
});

test('a price that cannot be kept says why, and stays typed', async ({ page }) => {
  await page.goto('/?printers=priceStuck');
  await button(page, 'Ink and maintenance').click();
  const field = page.getByLabel('Price of your cartridge: Color');
  await field.fill('30');
  await field.press('Enter');
  await expect(page.getByRole('alert')).toContainText('could not be saved');
  await expect(field).toHaveValue('30');
});

test('a printer that does not count its pages says so, and twin cartridges are told apart', async ({ page }) => {
  await page.goto('/?printers=pagesUncounted');
  await button(page, 'Ink and maintenance').click();
  await expect(page.locator('.ink-costs > li').first()).toContainText('does not say how many pages');
  await expect(page.getByLabel('Price of your cartridge: Black 1')).toHaveValue('€20.00');
  await expect(page.getByLabel('Price of your cartridge: Black 2')).toHaveValue('');
  await expectNothingCut(page);
});

test('the advice against pauses can be reminded, then stopped', async ({ page }) => {
  await page.goto('/?printers=inkCauses');
  await button(page, 'Ink and maintenance').click();
  await button(page, 'Remind me').click();
  await expect(page.locator('main')).toContainText('When you open the app after 10 days without printing.');
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'maintenance-reminder');
  await button(page, 'Stop reminding me').click();
  await expect(button(page, 'Remind me')).toBeVisible();
  await expect(page.locator('main')).toBeFocused();
});

test('a reminder that cannot be changed says why', async ({ page }) => {
  await page.goto('/?printers=reminderStuck');
  await button(page, 'Ink and maintenance').click();
  // The advice has changed since the reminder was set.
  await expect(page.locator('main')).toContainText('after 6 days without printing');
  await button(page, 'Remind me').click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page.locator('main')).not.toContainText('The printer did not answer.');
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'maintenance-reminder-stuck');
});

test('a reminder can be stopped when there is no advice any more', async ({ page }) => {
  await page.goto('/?printers=reminderAlone');
  await button(page, 'Ink and maintenance').click();
  await capture(page, 'maintenance-reminder-alone');
  await button(page, 'Stop reminding me').click();
  await expect(button(page, 'Stop reminding me')).toBeHidden();
  await expect(page.locator('main')).toBeFocused();
});

test('a long pause is told once', async ({ page }) => {
  await page.goto('/?printers=longPause');
  const note = page.getByText('This printer has not printed for at least 47 days.');
  await expect(note).toBeVisible();
  await button(page, 'Got it').click();
  await expect(note).toBeHidden();
  await expect(page.locator('main')).toBeFocused();
});

test('a note can be put away', async ({ page }) => {
  await page.goto('/?printers=photoTrayEmpty');
  await expect(page.getByText('The photo tray is empty.')).toBeVisible();
  await button(page, 'Got it').click();
  await expect(page.getByText('The photo tray is empty.')).toBeHidden();
  await expect(page.locator('main')).toBeFocused();
  // It was read: coming back to this screen does not bring it back.
  await button(page, 'Printer settings').click();
  await button(page, 'Back').click();
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
  await expect(page.getByText('The photo tray is empty.')).toBeHidden();
});

test('removing one of several printers leads back to the one that is left', async ({ page }) => {
  await page.goto('/?printers=several');
  await button(page, 'Printer settings').click();
  await button(page, 'Remove from the app').click();
  await button(page, 'Keep it').click();
  await expect(button(page, 'Remove from the app')).toBeFocused();
  await button(page, 'Remove from the app').click();
  await button(page, 'Remove').click();
  await expect(title(page)).toHaveText('Your Brother HL-L2350DW is working.');
});

test('the keyboard goes on after a new search', async ({ page }) => {
  await page.goto('/?printers=nothingFound');
  await expect(page.getByText('Search finished. Found: 0.')).toBeAttached();
  await button(page, 'Search again').focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('progressbar')).toBeVisible();
  await expect(page.locator('main')).toBeFocused();
});

test('the first printer is found and added', async ({ page }) => {
  await page.goto('/?printers=none');
  await expect(title(page)).toHaveText('Which printer is yours?');
  await expect(page.getByRole('progressbar')).toBeVisible();
  await expectAccessible(page);
  await capture(page, 'add-searching');
  await expect(page.getByRole('list', { name: 'Printers found' })).toBeVisible();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'add-found');
  await page.getByRole('button', { name: /HP Officejet 5740/ }).click();
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
});

test('when nothing is found, the address still works', async ({ page }) => {
  await page.goto('/?printers=nothingFound');
  await expect(title(page)).toHaveText('We found nothing');
  await page.getByText('Enter its address').click();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'add-nothing');
  const field = page.getByRole('textbox');
  await field.fill('printer!');
  await field.press('Enter');
  await expect(page.getByRole('alert')).toContainText('This is not an address.');
  await field.fill('192.0.2.10');
  await button(page, 'Add').click();
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
});

test('the menu changes the printer with the keyboard alone', async ({ page }) => {
  await page.goto('/?printers=several');
  const menu = page.getByRole('group', { name: 'Choose a printer' });
  await page.locator('.top-bar-device').focus();
  await page.keyboard.press('Enter');
  await expect(menu).toBeVisible();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'menu');
  await page.keyboard.press('Escape');
  await expect(menu).toBeHidden();
  await page.keyboard.press('Enter');
  await page.keyboard.press('Tab');
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  await expect(menu).toBeHidden();
  await expect(title(page)).toHaveText('Your Brother HL-L2350DW is working.');
  await expect(page.locator('.task')).toHaveCount(1);
});

test('another printer can be added, and those kept are not offered again', async ({ page }) => {
  await page.goto('/');
  await page.locator('.top-bar-device').click();
  await button(page, 'Add a printer').click();
  await expect(page.getByText('Already added')).toBeVisible();
  await expect(page.getByRole('button', { name: /^HP Officejet/ })).toHaveCount(1);
  await page.getByRole('button', { name: /^Brother/ }).click();
  await expect(title(page)).toHaveText('Your Brother HL-L2350DW is working.');
});

test('a printer is renamed, then removed', async ({ page }) => {
  await page.goto('/');
  await button(page, 'Printer settings').click();
  await expect(title(page)).toHaveText('HP Officejet 5740');
  await expect(page.locator('main')).toBeFocused();
  await expect(button(page, 'Save')).toBeDisabled();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'settings');
  await page.getByLabel('Name').fill('Office');
  await button(page, 'Save').click();
  await expect(title(page)).toHaveText('Office');
  await button(page, 'Remove from the app').click();
  await expect(button(page, 'Keep it')).toBeFocused();
  await expectAccessible(page);
  await capture(page, 'settings-remove');
  await button(page, 'Remove').click();
  await expect(title(page)).toHaveText('Which printer is yours?');
});

test('the printer tells how it is set', async ({ page }) => {
  await page.goto('/');
  await button(page, 'Printer settings').click();
  const row = (name: string) => page.getByRole('listitem').filter({ hasText: name });
  await expect(row('Default paper of the printer')).toContainText('A4');
  await expect(row('Goes to sleep').getByRole('button', { pressed: true })).toHaveText('5 min');
  await expect(row('Turns itself off')).toContainText('After 2 hours');
  await expect(row('Language of its screen')).toContainText('French');
  await expect(row('Installs its updates by itself')).toContainText('Yes');
  await expect(row('Password of its page')).toContainText('None');
  await row('Password of its page').scrollIntoViewIfNeeded();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'device-settings');
});

test.describe('in French, in the dark', () => {
  test.use({ locale: 'fr-FR', colorScheme: 'dark', viewport: { width: 960, height: 640 } });

  for (const scenario of ['', 'sleepNotTaken', 'sleepOthers']) {
    test(`the delay before sleep and its message fit: ${scenario || 'changed'}`, async ({ page }) => {
      await page.goto(scenario ? `/?printers=${scenario}` : '/');
      await button(page, 'Régler l’imprimante').click();
      await page.getByRole('button', { name: /^10.min$/ }).click();
      await expect(page.getByText(/10 minutes|5 minutes/).first()).toBeVisible();
      await expectNothingCut(page);
      await expectAccessible(page);
      await capture(page, `sleep-fr-${scenario || 'changed'}`);
    });
  }

  test('the language and its message fit', async ({ page }) => {
    await page.goto('/?printers=languageOthers');
    await button(page, 'Régler l’imprimante').click();
    await page.getByRole('combobox', { name: 'Langue de son écran' }).selectOption('Anglais');
    await expectNothingCut(page);
    await expectAccessible(page);
    await page.getByRole('button', { name: 'Changer la langue' }).scrollIntoViewIfNeeded();
    await capture(page, 'language-picked-fr');
    await button(page, 'Changer la langue').click();
    await expect(page.getByText(/Annuler ne remet que la langue/)).toBeVisible();
    await expectNothingCut(page);
    await expectAccessible(page);
    await capture(page, 'language-fr');
  });

  test('the sound of the keys and its message fit', async ({ page }) => {
    await page.goto('/?printers=soundOthers');
    await button(page, 'Régler l’imprimante').click();
    await page.getByRole('button', { name: 'Moyen', exact: true }).click();
    await expect(page.getByText(/Annuler ne remet que le son des touches/)).toBeVisible();
    await expectNothingCut(page);
    await expectAccessible(page);
    await capture(page, 'sound-fr');
  });
});

test('the delay before sleep is changed, checked, and put back', async ({ page }) => {
  await page.goto('/');
  await button(page, 'Printer settings').click();
  const choices = page.getByRole('group', { name: 'Goes to sleep' });
  const choice = (minutes: number) => choices.getByRole('button', { name: `${minutes} min`, exact: true });
  await choice(10).click();
  await expect(page.getByText('It now goes to sleep after 10 minutes: checked on the printer.')).toBeVisible();
  await expect(choice(10)).toHaveAttribute('aria-pressed', 'true');
  await expect(choice(10)).toBeFocused();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'sleep-changed');
  // The value it already has asks for nothing.
  await choice(10).click();
  await expect(choice(10)).toHaveAttribute('aria-pressed', 'true');
  await button(page, 'Undo').click();
  await expect(page.getByText('It now goes to sleep after 5 minutes: checked on the printer.')).toBeVisible();
  await expect(choice(5)).toHaveAttribute('aria-pressed', 'true');
  // The button went away with its message: the keyboard goes on from the choices.
  await expect(choices.locator(':focus')).toBeVisible();
  // The value it already had was not sent again.
  await button(page, 'Back').click();
  await button(page, 'What the app has sent').click();
  await expect(page.getByText(/^Go to sleep after/)).toContainText(['Go to sleep after 5 minutes', 'Go to sleep after 10 minutes']);
});

for (const [scenario, said, next, now] of [
  ['sleepNotTaken', 'It still goes to sleep after 5 minutes', 'Try again', 5],
  ['sleepNotOffered', 'The printer does not offer this delay', null, 5],
  ['sleepOthers', 'Another of its values changed at the same time.', 'Undo', 15],
  ['sleepUnverified', 'The change could not be checked', 'Try again', 5],
  ['sleepSilent', 'Nothing was changed', 'Try again', 5],
] as const) {
  test(`the delay before sleep, when it does not go as asked: ${scenario}`, async ({ page }) => {
    await page.goto(`/?printers=${scenario}`);
    await button(page, 'Printer settings').click();
    const choices = page.getByRole('group', { name: 'Goes to sleep' });
    await choices.getByRole('button', { name: '15 min' }).click();
    await expect(page.getByText(said)).toBeVisible();
    if (next) await expect(button(page, next)).toBeVisible();
    await expect(choices.getByRole('button', { pressed: true })).toHaveText(`${now} min`);
    await expectAccessible(page);
    await capture(page, scenario);
  });
}

test('the language is changed by its button only, checked, and put back', async ({ page }) => {
  await page.goto('/');
  await button(page, 'Printer settings').click();
  const list = page.getByRole('combobox', { name: 'Language of its screen' });
  const apply = button(page, 'Change the language');
  await expect(list).toHaveValue('fr');
  await expect(apply).toHaveCount(0);
  await list.selectOption('German');
  await expect(apply).toBeVisible();
  await expect(page.getByText(/^Its screen is now/)).toHaveCount(0);
  // Back to the one it is in: nothing to send.
  await list.selectOption('French');
  await expect(apply).toHaveCount(0);
  await list.selectOption('German');
  await apply.click();
  await expect(page.getByText('Its screen is now in this language: German. Checked on the printer.')).toBeVisible();
  await expect(list).toHaveValue('de');
  await expect(list).toBeFocused();
  await expect(apply).toHaveCount(0);
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'language-changed');
  // Picked by hand as well: once Undo has brought it back, nothing is left to send.
  await list.selectOption('French');
  await expect(apply).toBeVisible();
  await button(page, 'Undo').click();
  await expect(page.getByText('Its screen is now in this language: French. Checked on the printer.')).toBeVisible();
  await expect(list).toBeFocused();
  await expect(apply).toHaveCount(0);
  await button(page, 'Back').click();
  await button(page, 'What the app has sent').click();
  await expect(page.getByText(/^Language of its screen:/)).toContainText(['Language of its screen: French', 'Language of its screen: German']);
});

for (const [scenario, said, next, now] of [
  ['languageNotTaken', 'Its screen is still in this language: French', 'Try again', 'fr'],
  ['languageNotOffered', 'The printer does not offer this language', null, 'fr'],
  ['languageOthers', 'Undo only puts back the language.', 'Undo', 'de'],
  ['languageUnverified', 'The change could not be checked', 'Try again', 'fr'],
  ['languageSilent', 'Nothing was changed', 'Try again', 'fr'],
] as const) {
  test(`the language, when it does not go as asked: ${scenario}`, async ({ page }) => {
    await page.goto(`/?printers=${scenario}`);
    await button(page, 'Printer settings').click();
    const list = page.getByRole('combobox', { name: 'Language of its screen' });
    await list.selectOption('German');
    await button(page, 'Change the language').click();
    await expect(page.getByText(said)).toBeVisible();
    if (next) await expect(button(page, next)).toBeVisible();
    await expect(list).toHaveValue(now);
    await expectAccessible(page);
  });
}

test('the sound of the keys is changed, checked, and put back', async ({ page }) => {
  await page.goto('/');
  await button(page, 'Printer settings').click();
  const choices = page.getByRole('group', { name: 'Sound of the keys' });
  const choice = (name: string) => choices.getByRole('button', { name, exact: true });
  await expect(choice('Soft')).toHaveAttribute('aria-pressed', 'true');
  await choice('Medium').click();
  await expect(page.getByText('The sound of the keys is now: Medium. Checked on the printer.')).toBeVisible();
  await expect(choice('Medium')).toHaveAttribute('aria-pressed', 'true');
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'sound-changed');
  await button(page, 'Undo').click();
  await expect(page.getByText('The sound of the keys is now: Soft. Checked on the printer.')).toBeVisible();
  await expect(choices.locator(':focus')).toBeVisible();
  // A change of another setting takes the place of what was said of this one.
  await page.getByRole('group', { name: 'Goes to sleep' }).getByRole('button', { name: '10 min', exact: true }).click();
  await expect(page.getByText('It now goes to sleep after 10 minutes: checked on the printer.')).toBeVisible();
  await expect(page.getByText(/^The sound of the keys is now/)).toHaveCount(0);
  await expect(choice('Soft')).toHaveAttribute('aria-pressed', 'true');
  await button(page, 'Back').click();
  await button(page, 'What the app has sent').click();
  await expect(page.getByText(/^Sound of the keys:/)).toContainText(['Sound of the keys: Soft', 'Sound of the keys: Medium']);
});

for (const [scenario, said, next, now] of [
  ['soundNotTaken', 'The sound of the keys is still: Soft', 'Try again', 'Soft'],
  ['soundNotOffered', 'The printer does not offer this level', null, 'Soft'],
  ['soundOthers', 'Undo only puts back the sound of the keys.', 'Undo', 'Loud'],
  ['soundUnverified', 'The change could not be checked', 'Try again', 'Soft'],
  ['soundSilent', 'Nothing was changed', 'Try again', 'Soft'],
] as const) {
  test(`the sound of the keys, when it does not go as asked: ${scenario}`, async ({ page }) => {
    await page.goto(`/?printers=${scenario}`);
    await button(page, 'Printer settings').click();
    const choices = page.getByRole('group', { name: 'Sound of the keys' });
    await choices.getByRole('button', { name: 'Loud' }).click();
    await expect(page.getByText(said)).toBeVisible();
    if (next) await expect(button(page, next)).toBeVisible();
    await expect(choices.getByRole('button', { pressed: true })).toHaveText(now);
    await expectAccessible(page);
  });
}

test('automatic updates are explained before they are stopped on the page of the printer', async ({ page }) => {
  await page.goto('/');
  await button(page, 'Printer settings').click();
  await page.getByRole('button', { name: /^Installs its updates by itself/ }).click();
  await expect(title(page)).toHaveText('Keep your choice of cartridges');
  await expect(page.getByText('Your printer installs its updates by itself.')).toBeVisible();
  await expectNothingCut(page);
  await expectAccessible(page);
  await capture(page, 'cartridge-choice');
  await page.getByRole('button', { name: /^Stop automatic updates/ }).click();
  await expect(button(page, 'Keep as is')).toBeFocused();
  await expect(page.getByRole('alertdialog')).toHaveAccessibleDescription(/stay refused.*security fixes.*printer’s own page/);
  await expectAccessible(page);
  await capture(page, 'cartridge-choice-ask');
  await button(page, 'Keep as is').click();
  await expect(page.getByRole('alertdialog')).toHaveCount(0);
  await page.getByRole('button', { name: /^Stop automatic updates/ }).click();
  await button(page, 'Open the printer’s page').click();
  await expect(page.locator('.device-page')).toBeVisible();
  await button(page, 'Back').click();
  await expect(title(page)).toHaveText('Keep your choice of cartridges');
  await button(page, 'Settings').click();
  await expect(title(page)).toHaveText('HP Officejet 5740');
});

test('the choice of cartridges never claims more than the printer tells', async ({ page }) => {
  const told = { settingsUpdatesOff: 'does not update by itself', settingsUntold: 'does not say whether', settingsBusy: 'could not tell whether', settingsSilent: 'could not be read' };
  for (const [scenario, text] of Object.entries(told)) {
    await page.goto(`/?printers=${scenario}`);
    await button(page, 'Printer settings').click();
    await page.getByRole('button', { name: /^Keep your choice of cartridges/ }).click();
    await expect(page.getByText(text)).toBeVisible();
    await expect(page.getByText('Keep automatic updates')).toHaveCount(0);
    await expect(page.getByText('Before you buy another brand')).toBeVisible();
    await expect(button(page, 'Open the printer’s page')).toBeVisible();
    await expect(button(page, 'Try again')).toHaveCount(scenario === 'settingsBusy' || scenario === 'settingsSilent' ? 1 : 0);
    await expectNothingCut(page);
    await expectAccessible(page);
    await capture(page, `cartridge-choice-${scenario}`);
  }
});

test('settings that cannot be read are asked for again', async ({ page }) => {
  await page.goto('/?printers=settingsSilent');
  await button(page, 'Printer settings').click();
  await expect(page.getByText('Its settings could not be read')).toBeVisible();
  await expectAccessible(page);
  await button(page, 'Try again').click();
  await expect(page.getByText('Its settings could not be read')).toBeVisible();
});

test('a printer that tells little is not said to have no setting', async ({ page }) => {
  await page.goto('/?printers=settingsUntold');
  await button(page, 'Printer settings').click();
  await expect(page.getByText('does not tell its settings here')).toBeVisible();
  for (const scenario of ['settingsCut', 'settingsBusy']) {
    await page.goto(`/?printers=${scenario}`);
    await button(page, 'Printer settings').click();
    await expect(page.getByText('Some settings may be missing')).toBeVisible();
    await expect(button(page, 'Try again')).toBeVisible();
  }
});

test('the printer tab always leads back to the printer', async ({ page }) => {
  await page.goto('/');
  await button(page, 'It won’t print').click();
  await expect(title(page)).toHaveText('It won’t print');
  await page.getByRole('navigation').getByRole('button', { name: 'Printer' }).click();
  await expect(title(page)).toHaveText('Your HP Officejet 5740 is ready.');
});

test('texts 40 % longer still fit on every printer screen', async ({ page }) => {
  await page.route('**/locales/en.json*', async (route) => {
    const response = await route.fetch();
    const longer = (await response.text()).replace(/: ?"((?:[^"\\]|\\.)*)"/g, (_, text: string) => `: "${text}${'x'.repeat(Math.ceil(text.length * 0.4))}"`);
    await route.fulfill({ response, body: longer });
  });
  await page.goto('/?printers=paperEmpty');
  await expect(title(page)).toContainText('xx');
  await expectNothingCut(page);
  await page.getByRole('button', { name: /^Printer settingsx/ }).click();
  await expectNothingCut(page);
  await page.getByRole('button', { name: /^Keep your choice of cartridgesx/ }).click();
  await expectNothingCut(page);
  await page.goto('/?printers=nothingFound');
  await expect(title(page)).toContainText('We found nothingx');
  await expectNothingCut(page);
});
