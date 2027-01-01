import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

const shownBy: Readonly<Record<string, string>> = {
  opening: '.device-page-waiting',
  unverified: '.message',
  newCertificate: '.message',
  noAnswer: '.message',
  stopped: '.message',
  link: '.message',
  download: '.message',
};

async function open(page: Page, state: string) {
  await page.goto(`/?printers=ready&page=${state}`);
  await page.getByRole('button', { name: /^(Printer settings|Régler l’imprimante)$/ }).click();
  await page.locator('button:has(.lucide-globe)').click();
  await expect(page.locator('.device-page')).toBeVisible();
}

test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

for (const colorScheme of ['light', 'dark'] as const) {
  for (const locale of ['en-US', 'fr-FR'] as const) {
    test.describe(`${colorScheme}, ${locale}`, () => {
      test.use({ colorScheme, locale });

      test('every state of the page of a printer', async ({ page }) => {
        test.slow();
        for (const [state, shown] of Object.entries(shownBy)) {
          await open(page, state);
          await expect(page.locator(`.device-page ${shown}`)).toBeVisible();
          await expectNothingCut(page);
          await expectAccessible(page);
          const folder = process.env.APP_SCREENSHOTS;
          if (folder) await page.screenshot({ path: `${folder}/device-page-${state}-${colorScheme}-${locale}.png` });
        }
      });
    });
  }
}

test('the page opens once the user accepts the printer', async ({ page }) => {
  await open(page, 'unverified');
  await page.getByRole('button', { name: 'Open the page', exact: true }).click();
  await expect(page.locator('.device-page .message')).toHaveCount(0);
  await expect(page.locator('.device-page-address')).toHaveText('http://printer.example/');
});

test('a page that did not come is asked for again', async ({ page }) => {
  await open(page, 'noAnswer');
  await page.getByRole('button', { name: 'Try again', exact: true }).click();
  await expect(page.locator('.device-page .message')).toHaveCount(0);
});

test('the page makes way for a menu, and comes back', async ({ page }) => {
  await open(page, '');
  const root = page.locator('html');
  await expect(root).toHaveAttribute('data-device-page', 'open');
  await page.locator('.top-bar-device').click();
  await expect(page.locator('#printer-menu')).toBeVisible();
  await expect(root).toHaveAttribute('data-device-page', 'covered');
  await page.keyboard.press('Escape');
  await expect(root).toHaveAttribute('data-device-page', 'open');
});

test('the way back stays in sight in a small window', async ({ page }) => {
  await page.setViewportSize({ width: 960, height: 420 });
  await open(page, '');
  await page.locator('.device-page-place').evaluate((place) => place.scrollIntoView({ block: 'end' }));
  const back = (await page.locator('.device-page button').first().boundingBox())!;
  const bar = (await page.locator('.top-bar').boundingBox())!;
  expect(back.y).toBeGreaterThanOrEqual(bar.y + bar.height - 1);
  expect(back.y + back.height).toBeLessThan(420);
});

test('the place left for the page is large enough to use it', async ({ page }) => {
  await open(page, '');
  const place = (await page.locator('.device-page-place').boundingBox())!;
  expect(place.width).toBeGreaterThan(850);
  expect(place.height).toBeGreaterThan(380);
  await page.locator('.device-page button').first().click();
  await expect(page.locator('button:has(.lucide-globe)')).toBeVisible();
});
