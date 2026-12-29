import { expect, type Page, test } from '@playwright/test';
import { join } from 'node:path';
import { expectAccessible, expectNothingCut } from './checks';

const folder = process.env.APP_SCREENSHOTS;

test.use({ viewport: { width: 960, height: 640 } });

async function check(page: Page, name: string) {
  await expectNothingCut(page);
  await expectAccessible(page);
  if (folder) await page.screenshot({ path: join(folder, `${name}.png`) });
}

const banner = (page: Page) => page.locator('.app > .message');
const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });

for (const [locale, colorScheme] of [['en-US', 'light'], ['fr-FR', 'dark']] as const) {
  test.describe(`${locale}, ${colorScheme}`, () => {
    test.use({ locale, colorScheme });

    for (const scenario of ['available', 'downloading', 'waiting', 'installing', 'installed', 'untrusted', 'downloadFailed', 'installFailed']) {
      test(`${scenario} is told over the screen`, async ({ page }) => {
        await page.goto(`/?updates=${scenario}`);
        await expect(banner(page)).toHaveCount(1);
        await check(page, `update-${scenario}-${locale}`);
      });
    }

    for (const scenario of ['idle', 'store', 'none', 'never', 'available', 'waiting', 'checkFailed']) {
      test(`${scenario} is told in the settings`, async ({ page }) => {
        await page.goto(`/?updates=${scenario}`);
        await page.locator('.top-bar .icon-button').click();
        await expect(page.getByRole('dialog')).toBeVisible();
        await page.locator('.preferences').evaluate((window) => window.scrollTo(0, window.scrollHeight));
        await check(page, `update-settings-${scenario}-${locale}`);
      });
    }
  });
}

test('what is new is shown before anything is downloaded', async ({ page }) => {
  await page.goto('/?updates=available');
  await button(page, 'See').click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByRole('listitem')).toHaveCount(3);
  await expect(dialog).toContainText('24 MB');
  await expect(dialog.getByRole('button', { name: 'Later' })).toBeFocused();
  await check(page, 'update-details');
  await button(page, 'Update').click();
  await expect(dialog).toBeHidden();
  await expect(banner(page)).toContainText('is downloading');
  await button(page, 'Cancel').click();
  await expect(banner(page)).toContainText('is ready');
});

test('later hides it, and the settings still offer it', async ({ page }) => {
  await page.goto('/?updates=available');
  await button(page, 'Later').click();
  await expect(banner(page)).toHaveCount(0);
  await expect(page.locator('main')).toBeFocused();
  await page.locator('.top-bar .icon-button').click();
  await button(page, 'See').click();
  await expect(page.getByRole('dialog')).toContainText('is ready');
});

test('an update that failed can be tried again', async ({ page }) => {
  await page.goto('/?updates=untrusted');
  await button(page, 'Try again').click();
  await expect(banner(page)).toContainText('is downloading');
});

test('the checks are turned off and on with the keyboard', async ({ page }) => {
  await page.goto('/');
  await expect(banner(page)).toHaveCount(0);
  await page.locator('.top-bar .icon-button').click();
  const choice = page.getByRole('switch', { name: 'Tell me about new versions' });
  await expect(choice).toBeChecked();
  await choice.press('Space');
  await expect(choice).not.toBeChecked();
  await choice.press('Space');
  await expect(choice).toBeChecked();
});

test('a check asked for in the settings says what it found', async ({ page }) => {
  await page.goto('/?updates=never');
  await page.locator('.top-bar .icon-button').click();
  await button(page, 'Check now').click();
  await expect(page.getByRole('dialog')).toContainText('Version 0.2.0 is ready');
});
