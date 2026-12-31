import { expect, type Page, test } from '@playwright/test';
import { expectAccessible, expectNothingCut } from './checks';

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const states = ['ready', 'received', 'one', 'arriving', 'first', 'public', 'offline', 'blocked', 'expired'];

async function open(page: Page, state: string) {
  await page.goto(`/?printers=ready&phone=${state === 'ready' ? '' : state}`);
  await page.locator('.top-bar-tab').first().click();
  await page.locator('button:has(.lucide-smartphone)').click();
  await expect(page.locator('.phone-news')).toBeAttached();
}

/** @param name Of the picture, for a person to look at. */
async function check(page: Page, name: string) {
  await expectNothingCut(page);
  await expectAccessible(page);
  const folder = process.env.APP_SCREENSHOTS;
  if (folder) await page.screenshot({ path: `${folder}/${name}.png` });
}

test.describe('on the computer', () => {
  test.use({ locale: 'en-US', viewport: { width: 960, height: 640 } });

  for (const colorScheme of ['light', 'dark'] as const) {
    for (const locale of ['en-US', 'fr-FR'] as const) {
      test.describe(`${colorScheme}, ${locale}`, () => {
        test.use({ colorScheme, locale });

        test('every state of the screen', async ({ page }) => {
          test.slow();
          for (const state of states) {
            await open(page, state);
            const shown = state === 'ready' || state === 'first' ? '.phone-card svg' : ['received', 'one', 'arriving'].includes(state) ? '.phone-news h2' : '.message';
            await expect(page.locator(shown).first()).toBeVisible();
            await check(page, `phone-${state}-${colorScheme}-${locale}`);
          }
        });
      });
    }
  }

  test('what was received goes to the print screen, and nothing prints', async ({ page }) => {
    await open(page, 'received');
    await expect(page.getByRole('heading', { name: '3 files received' })).toBeVisible();
    await button(page, 'Delete IMG_2042.jpg').click();
    await expect(page.getByRole('heading', { name: '2 files received' })).toBeVisible();
    await button(page, 'Get the 2 files ready to print').click();
    await expect(page.locator('.print-start')).toBeEnabled();
    await expect(page.locator('.run')).toHaveCount(0);
    await expect(page.getByText('IMG_2041.jpg').first()).toBeVisible();
  });

  test('nothing is taken while a file is on its way', async ({ page }) => {
    await open(page, 'arriving');
    await expect(page.locator('.phone-news')).toContainText('A file is on its way');
    await expect(button(page, 'Get the file ready to print')).toBeDisabled();
  });

  test('what there is no room for waits, and it is said', async ({ page }) => {
    await open(page, 'many');
    await button(page, 'Get the 4 files ready to print').click();
    await expect(page.getByText('The others were left out.')).toBeVisible();
    await expect(page.locator('.print-start')).toBeEnabled();
  });

  test('the print screen leads there too, and Back returns', async ({ page }) => {
    await page.goto('/?printers=ready');
    await page.locator('.top-bar-tab').nth(0).click();
    await page.getByRole('button', { name: /^Print\b/ }).first().click();
    await page.locator('.print-ways button:has(.lucide-smartphone)').click();
    await expect(page.getByRole('img', { name: 'QR code to scan with your phone' })).toBeVisible();
    await page.locator('.page button').first().click();
    await expect(page.locator('.print-ways')).toBeVisible();
  });
});

test.describe('on the phone', () => {
  test.use({ locale: 'en-US', viewport: { width: 390, height: 780 }, hasTouch: true });

  interface Computer { scanPages: number; isOpen: boolean; names: string[]; answers: number[] }

  async function visit(page: Page, scanPages = 3): Promise<Computer> {
    const computer: Computer = { scanPages, isOpen: true, names: [], answers: [] };
    await page.route('**/phone/state', (route) => computer.isOpen
      ? route.fulfill({ json: { product: 'Printer app', computer: 'OFFICE-PC', scanPages: computer.scanPages, largestFile: 1_000_000 } })
      : route.fulfill({ status: 404 }));
    await page.route('**/phone/files', (route) => {
      computer.names.push(decodeURIComponent(route.request().headers()['x-file-name'] ?? ''));
      return route.fulfill({ status: computer.answers.shift() ?? 204 });
    });
    await page.goto('/phone/index.html');
    await expect(page.locator('h1')).toBeVisible();
    return computer;
  }

  async function send(page: Page, files: { name: string; mimeType: string; buffer: Buffer }[]) {
    const chooser = page.waitForEvent('filechooser');
    await page.getByRole('button', { name: /^Send / }).click();
    await (await chooser).setFiles(files);
  }

  const photo = (name: string, size = 100) => ({ name, mimeType: 'image/jpeg', buffer: Buffer.alloc(size) });

  for (const colorScheme of ['light', 'dark'] as const) {
    for (const locale of ['en-US', 'fr-FR'] as const) {
      test.describe(`${colorScheme}, ${locale}`, () => {
        test.use({ colorScheme, locale });

        test('every screen of the page', async ({ page }) => {
          const look = (name: string) => check(page, `mobile-${name}-${colorScheme}-${locale}`);
          const computer = await visit(page);
          await look('home');
          await page.locator('main button').nth(1).click();
          await look('scan');
          await page.locator('main button').last().click();
          await expect(page.locator('main a[download]')).toHaveCount(3);
          await look('pictures');
          await page.locator('main button').first().click();
          await page.locator('main button').first().click();
          computer.answers = [204, 415];
          const chooser = page.waitForEvent('filechooser');
          await page.locator('main button').first().click();
          await (await chooser).setFiles([photo('IMG_2041.jpg'), photo('A very long name of a film of the holidays by the sea.jpg'), photo('huge.jpg', 1_000_001)]);
          await expect(page.locator('li.refused')).toHaveCount(2);
          await look('sent');
          computer.isOpen = false;
          await expect(page.locator('main button')).toHaveCount(0, { timeout: 15_000 });
          await look('over');
        });
      });
    }
  }

  test('names of any language arrive whole, and long ones keep their end', async ({ page }) => {
    const computer = await visit(page);
    const long = `${'x'}${'😀'.repeat(90)}.jpg`;
    await send(page, [photo('Été à Nîmes.jpg'), photo('写真.jpg'), photo(long)]);
    await expect(page.getByRole('heading', { name: 'It is on the computer' })).toBeVisible();
    expect(computer.names).toEqual(['Été à Nîmes.jpg', '写真.jpg', `${'😀'.repeat(76)}.jpg`]);
  });

  test('a lost connection is told, and the rest still leaves', async ({ page }) => {
    const computer = await visit(page);
    computer.answers = [500];
    await send(page, [photo('a.jpg'), photo('b.jpg')]);
    await expect(page.getByRole('heading', { name: 'Some files did not arrive' })).toBeVisible();
    await expect(page.locator('li.refused')).toContainText('The connection was lost');
    await expect(page.locator('li.arrived')).toContainText('b.jpg');
  });

  test('a scan made meanwhile can be picked up', async ({ page }) => {
    const computer = await visit(page, 0);
    const scan = page.getByRole('button', { name: /^Pick up a scan/ });
    await expect(scan).toBeDisabled();
    computer.scanPages = 1;
    await expect(scan).toBeEnabled({ timeout: 10_000 });
    await scan.click();
    await expect(page.locator('a[download]')).toHaveCount(2);
  });
});
