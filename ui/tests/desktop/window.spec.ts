import { execFile } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';
import { expect, test } from '@playwright/test';
import { RealApp } from './realApp';

const script = fileURLToPath(new URL('windowButtons.ps1', import.meta.url));

async function windowButtons(app: RealApp, action: 'minimize' | 'maximize' | 'close' | 'restore' | 'names' | 'picture'): Promise<string[]> {
  const { stdout } = await promisify(execFile)('pwsh', ['-NoProfile', '-File', script, '-ProcessId', String(app.processId), '-Action', action]);
  return stdout.trim().split(/\r?\n/);
}

test('the buttons of the window answer the mouse', async () => {
  const app = await RealApp.start();
  try {
    await expect(app.page.locator('.top-bar')).toBeVisible();
    expect(await windowButtons(app, 'maximize')).toEqual(['maximized']);
    expect(await windowButtons(app, 'maximize')).toEqual(['normal']);
    expect(await windowButtons(app, 'minimize')).toEqual(['minimized']);
    expect(await windowButtons(app, 'restore')).toEqual(['normal']);
    expect(await windowButtons(app, 'close')).toEqual(['closed']);
  } finally {
    await app.stopAndForget();
  }
});

test('the buttons of the window are drawn like the bar', async () => {
  const app = await RealApp.start();
  try {
    await expect(app.page.locator('.top-bar')).toBeVisible();
    // The black of the bar all around, and a sign in the middle of each.
    expect(await windowButtons(app, 'picture')).toEqual(['101214 sign', '101214 sign', '101214 sign']);
  } finally {
    await app.stopAndForget();
  }
});

test('the buttons of the window have names for screen readers', async () => {
  const app = await RealApp.start();
  try {
    await expect(app.page.locator('.top-bar')).toBeVisible();
    const names = await windowButtons(app, 'names');
    expect([
      ['Minimize', 'Maximize', 'Close'],
      ['Réduire', 'Agrandir', 'Fermer'],
    ]).toContainEqual(names);
  } finally {
    await app.stopAndForget();
  }
});
