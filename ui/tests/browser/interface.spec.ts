import AxeBuilder from '@axe-core/playwright';
import { expect, type Page, test } from '@playwright/test';

const tabs = { en: ['Print', 'Scan', 'Copy', 'Documents', 'Printer'], fr: ['Imprimer', 'Numériser', 'Photocopier', 'Documents', 'Imprimante'] };

async function expectNothingCut(page: Page) {
  const cut = await page.evaluate(() => {
    const wide = [document.documentElement, ...document.querySelectorAll('main, .top-bar, .top-bar-tab, .preferences, .segment-option')];
    return wide.filter((element) => element.scrollWidth > element.clientWidth + 1).map((element) => element.className || element.tagName);
  });
  expect(cut).toEqual([]);
}

/** Measured once the colours have settled: halfway through a transition, none is the right one. */
async function expectAccessible(page: Page): Promise<void> {
  await page.evaluate(() => Promise.allSettled(document.getAnimations().map((animation) => animation.finished)));
  expect((await new AxeBuilder({ page }).analyze()).violations).toEqual([]);
}

for (const colorScheme of ['light', 'dark'] as const) {
  for (const language of ['en', 'fr'] as const) {
    test.describe(`${colorScheme}, ${language}`, () => {
      test.use({ colorScheme, locale: language === 'fr' ? 'fr-FR' : 'en-US', viewport: { width: 960, height: 640 } });

      test('every section is readable, reachable and accessible', async ({ page }) => {
        const problems: string[] = [];
        page.on('console', (message) => message.type() === 'error' && problems.push(message.text()));
        page.on('pageerror', (error) => problems.push(error.message));
        await page.goto('/');
        await expect(page.locator('html')).toHaveAttribute('lang', language);
        await expect.poll(() => page.locator('.top-bar-brand').evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
        expect(await page.evaluate(() => document.fonts.ready.then((fonts) => [...fonts].map((font) => font.status)))).toEqual(['loaded']);
        for (const name of tabs[language]) {
          const tab = page.getByRole('navigation').getByRole('button', { name, exact: true });
          await tab.click();
          await expect(tab).toHaveAttribute('aria-current', 'page');
          await expect(page.getByRole('heading', { level: 1 })).toContainText(name);
          await expectNothingCut(page);
          await expectAccessible(page);
        }
        expect(problems).toEqual([]);
      });

      test('the settings window is accessible', async ({ page }) => {
        await page.goto('/');
        await page.locator('.top-bar .icon-button').click();
        await expect(page.getByRole('dialog')).toBeVisible();
        await expectNothingCut(page);
        await expectAccessible(page);
      });
    });
  }
}

test('texts 40 % longer still fit in the smallest window', async ({ page }) => {
  await page.setViewportSize({ width: 960, height: 640 });
  await page.route('**/locales/en.json*', async (route) => {
    const response = await route.fetch();
    const longer = (await response.text()).replace(/: ?"((?:[^"\\]|\\.)*)"/g, (_, text: string) => `: "${text}${'x'.repeat(Math.ceil(text.length * 0.4))}"`);
    await route.fulfill({ response, body: longer });
  });
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1 })).toContainText('xx');
  await expectNothingCut(page);
});

test('the settings work with the keyboard alone', async ({ page }) => {
  await page.goto('/');
  const open = page.getByRole('button', { name: 'App settings' });
  await open.focus();
  await page.keyboard.press('Enter');
  const dialog = page.getByRole('dialog', { name: 'App settings' });
  await expect(dialog).toBeVisible();

  await dialog.getByRole('radio', { name: 'Same as Windows' }).last().focus();
  await page.keyboard.press('ArrowRight');
  await page.keyboard.press('ArrowRight');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');

  await dialog.getByRole('radio', { name: 'Same as Windows' }).first().focus();
  await page.keyboard.press('ArrowRight');
  await expect(page.getByRole('dialog', { name: 'Réglages de l’appli' })).toBeVisible();

  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toBeHidden();
  await expect(page.getByRole('button', { name: 'Réglages de l’appli' })).toBeFocused();
});

test('states stay visible in high contrast', async ({ page }) => {
  await page.emulateMedia({ forcedColors: 'active' });
  await page.goto('/');
  await expect(page.getByRole('navigation')).toBeVisible();
  const [current, other] = await page.evaluate(() =>
    ['[aria-current]', ':not([aria-current])'].map((state) => getComputedStyle(document.querySelector(`.top-bar-tab${state}`)!).borderTopColor),
  );
  expect(current).not.toBe(other);
});
