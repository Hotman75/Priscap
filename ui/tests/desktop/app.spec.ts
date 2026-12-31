import { readdir, readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { expect, test } from '@playwright/test';
import { RealApp } from './realApp';

test('the real app answers commands, shows images and keeps the settings', async () => {
  let app = await RealApp.start();
  try {
    const { page } = app;
    const icon = page.locator('.top-bar-brand > img');
    await expect(icon).toHaveAttribute('src', /\/content\//);
    await expect.poll(() => icon.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
    expect(await page.evaluate(() => document.fonts.ready.then((fonts) => [...fonts].map((font) => font.status)))).toEqual(['loaded']);

    await page.locator('.top-bar .icon-button').click();
    await page.getByText('Français', { exact: true }).click();
    await page.getByText('Sombre', { exact: true }).click();
    await page.getByText('Économe', { exact: true }).click();
    await expect(page.getByRole('heading', { name: 'Réglages de l’appli' })).toBeVisible();
    // The file may not be there yet: a failure would end the wait.
    const saved = () => readFile(join(app.folder, 'settings.json'), 'utf8').then(JSON.parse).catch(() => null);
    await expect.poll(saved).toMatchObject({ data: { theme: 'dark', language: 'french', inkSaving: 'balanced' } });
    if (process.env.APP_SCREENSHOTS) await page.screenshot({ path: join(process.env.APP_SCREENSHOTS, 'app-settings.png') });
    expect(app.problems).toEqual([]);
    await app.stop();

    app = await RealApp.start(app.folder);
    await expect(app.page.locator('html')).toHaveAttribute('data-theme', 'dark');
    await expect(app.page.locator('html')).toHaveAttribute('lang', 'fr');
    const prefersDark = () => app.page.evaluate(() => matchMedia('(prefers-color-scheme: dark)').matches);
    expect(await prefersDark()).toBe(true);
    await app.page.locator('.top-bar .icon-button').click();
    await expect(app.page.getByRole('radio', { name: 'Économe', exact: true })).toBeChecked();
    await app.page.getByText('Clair', { exact: true }).click();
    await expect.poll(prefersDark).toBe(false);
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
  }
});

test('the interface has no way out of the app', async () => {
  const app = await RealApp.start();
  try {
    const address = app.page.url();
    // A page of the interface may not even ask for another site.
    const answer = await app.page.evaluate(() => fetch('https://example.com/').then(() => 'answered', () => 'refused'));
    expect(answer).toBe('refused');
    await app.page.evaluate(() => void (location.href = 'https://example.com/'));
    await app.page.waitForTimeout(500);
    expect(app.page.url()).toBe(address);
  } finally {
    await app.stopAndForget();
  }
});

test('opening the app twice keeps a single program', async () => {
  const app = await RealApp.start();
  try {
    expect(await app.openAgain()).toBe(0);
    await expect(app.page.locator('.top-bar')).toBeVisible();
  } finally {
    await app.stopAndForget();
  }
});

test('the interface comes back after a crash, and the log says so', async () => {
  const app = await RealApp.start();
  try {
    const page = await app.crashPage();
    await expect(page.locator('.top-bar')).toBeVisible();
    const logs = join(app.folder, 'logs');
    const [today] = await readdir(logs);
    expect(await readFile(join(logs, today!), 'utf8')).toContain('RenderProcessExited');
  } finally {
    await app.stopAndForget();
  }
});
