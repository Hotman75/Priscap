import { readdir, readFile } from 'node:fs/promises';
import { createServer } from 'node:net';
import { join } from 'node:path';
import { type Browser, chromium, expect, type Page, test } from '@playwright/test';
import { RealApp } from './realApp';
import { SimulatedPrinter } from './simulatedPrinter';

/**
 * The page of the printer has a browser of its own, with a port of its own. Accepting a certificate opens another one,
 * while the folder of the first is still being deleted: only the one that answers counts.
 */
async function devicePage(app: RealApp): Promise<{ browser: Browser; page: Page }> {
  const root = join(app.folder, 'device-page');
  const shown = await app.page.locator('.device-page-address').textContent();
  const connect = async () => {
    for (const name of await readdir(root).catch(() => [])) {
      const [port] = (await readFile(join(root, name, 'EBWebView', 'DevToolsActivePort'), 'utf8').catch(() => '')).split('\n');
      const browser = port ? await chromium.connectOverCDP(`http://127.0.0.1:${port}`, { timeout: 2_000 }).catch(() => null) : null;
      const page = browser?.contexts()[0]?.pages()[0];
      // An error page is at the address it stands for, except in its own eyes.
      if (browser && page && (await page.evaluate(() => location.href).catch(() => '')) === shown) return { browser, page };
      await browser?.close();
    }
    return null;
  };
  let inside: Awaited<ReturnType<typeof connect>> = null;
  await expect.poll(async () => (inside = await connect()) !== null, { timeout: 30_000 }).toBe(true);
  return inside!;
}

/** Counts who comes: nobody may. Only heard on this machine. */
async function listener(host: string) {
  let visits = 0;
  const server = createServer((socket) => {
    visits += 1;
    socket.destroy();
  });
  await new Promise<void>((resolve) => server.listen(0, host, resolve));
  const { port } = server.address() as { port: number };
  return { port, visits: () => visits, close: () => server.close() };
}

/** Ready to open the page of the printer, with its button in sight. */
async function toSettings(page: Page, printer: SimulatedPrinter): Promise<void> {
  await page.locator('.top-bar .icon-button').click();
  await page.getByText('English', { exact: true }).click();
  await page.keyboard.press('Escape');
  await page.getByText('Enter its address').click();
  await page.getByRole('textbox').fill(printer.address);
  await page.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(page.getByRole('heading', { level: 1 })).toContainText('is ready.', { timeout: 20_000 });
  await page.getByRole('button', { name: 'Printer settings' }).click();
}

test('the page of the printer is shown in the app, shut away from everything else', async () => {
  test.setTimeout(120_000);
  const printer = await SimulatedPrinter.start();
  const app = await RealApp.start().catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  const [near, other] = [await listener('127.0.0.1'), await listener('127.0.0.2')];
  let inside: Awaited<ReturnType<typeof devicePage>> | undefined;
  try {
    const { page } = app;
    await toSettings(page, printer);
    await page.getByRole('button', { name: /^All other settings/ }).click();
    const address = page.locator('.device-page-address');
    await expect(address).toHaveText(`http://${printer.address}/`, { timeout: 30_000 });
    inside = await devicePage(app);
    const web = inside.page;
    await expect(web.getByRole('heading', { name: 'Simulated printer' })).toBeVisible();

    await test.step('it fills the place left for it', async () => {
      const place = (await page.locator('.device-page-place').boundingBox())!;
      const size = await web.evaluate(() => ({ width: innerWidth, height: innerHeight }));
      expect(Math.abs(size.width - place.width)).toBeLessThanOrEqual(2);
      expect(Math.abs(size.height - place.height)).toBeLessThanOrEqual(2);
    });

    await test.step('a link within the printer is followed', async () => {
      await web.getByRole('link', { name: 'Sleep' }).click();
      await expect(address).toHaveText(`http://${printer.address}/sleep`);
      await web.getByRole('link', { name: 'Home' }).click();
      await expect(address).toHaveText(`http://${printer.address}/`);
    });

    await test.step('a link that leaves it is not, and it is said', async () => {
      await web.getByRole('link', { name: 'Support on the site of the maker' }).click();
      await expect(page.getByText('That link leaves the printer: we did not open it.')).toBeVisible();
      await expect(web.getByRole('heading', { name: 'Simulated printer' })).toBeVisible();
      await web.getByRole('link', { name: 'News in another window' }).click();
      await expect(web.getByRole('heading', { name: 'Simulated printer' })).toBeVisible();
      expect(inside!.browser.contexts().flatMap((context) => context.pages())).toHaveLength(1);
    });

    await test.step('a file is not taken', async () => {
      await web.getByRole('link', { name: 'Report' }).click();
      await expect(page.getByText('The page wanted to send a file: we did not take it.')).toBeVisible();
    });

    await test.step('nothing else on the network is reached, nor the app', async () => {
      const addresses = [`localhost:${near.port}`, `127.0.0.2:${other.port}`];
      const outcomes = await web.evaluate(async (hosts) => {
        const after = (wait: (done: (outcome: string) => void) => void) =>
          new Promise<string>((resolve) => {
            wait(resolve);
            setTimeout(() => resolve('silent'), 4000);
          });
        return Promise.all(
          hosts.flatMap((host) => [
            fetch(`http://${host}/`, { mode: 'no-cors' }).then((r) => `answered ${r.type} ${r.status}`, () => 'refused'),
            after((done) => {
              const socket = new WebSocket(`ws://${host}/`);
              socket.onopen = () => done('opened');
              socket.onerror = () => done('refused');
            }),
            after((done) => {
              const image = new Image();
              image.onload = () => done('opened');
              image.onerror = () => done('refused');
              image.src = `http://${host}/a.png`;
            }),
            after((done) => {
              const frame = document.createElement('iframe');
              frame.src = `http://${host}/`;
              document.body.append(frame);
              setTimeout(() => done('refused'), 1500);
            }),
          ]),
        );
      }, addresses);
      expect(outcomes).not.toContain('opened');
      expect([near.visits(), other.visits()]).toEqual([0, 0]);
      // The object is always there; it must lead to nothing.
      const answer = await web.evaluate(() => {
        const { webview } = (window as unknown as { chrome: { webview: EventTarget & { postMessage(text: string): void } } }).chrome;
        return new Promise<string>((resolve) => {
          webview.addEventListener('message', () => resolve('answered'));
          try {
            webview.postMessage(JSON.stringify({ id: 1, command: 'settings.get', payload: {} }));
          } catch {
            resolve('refused');
          }
          setTimeout(() => resolve('silent'), 1500);
        });
      });
      expect(answer).not.toBe('answered');
      // A direct connection would go around every rule on addresses.
      expect(await web.evaluate(() => ['RTCPeerConnection', 'WebTransport', 'showOpenFilePicker', 'showSaveFilePicker', 'showDirectoryPicker'].filter((name) => name in window))).toEqual([]);
    });

    await test.step('it goes with its screen', async () => {
      await page.locator('.device-page button').first().click();
      await expect(page.getByRole('button', { name: /^All other settings/ })).toBeVisible();
      await expect.poll(async () => (await readdir(join(app.folder, 'device-page')).catch(() => [])).length, { timeout: 20_000 }).toBe(0);
    });
    expect(app.problems).toEqual([]);
  } finally {
    await inside?.browser.close().catch(() => {});
    near.close();
    other.close();
    await app.stopAndForget();
    await printer.stop();
  }
});

test('the page is shown too when it is encrypted, renamed or behind a password', async () => {
  test.setTimeout(150_000);
  const printer = await SimulatedPrinter.start();
  const app = await RealApp.start().catch(async (error: unknown) => {
    await printer.stop();
    throw error;
  });
  try {
    const { page } = app;
    await toSettings(page, printer);
    const address = page.locator('.device-page-address');
    const enter = () => page.getByRole('button', { name: /^All other settings/ }).click();
    const leave = async () => {
      await page.locator('.device-page button').first().click();
      await expect.poll(async () => (await readdir(join(app.folder, 'device-page')).catch(() => [])).length, { timeout: 20_000 }).toBe(0);
    };
    const title = async (name: string) => {
      const inside = await devicePage(app);
      await expect(inside.page.getByRole('heading', { name })).toBeVisible();
      await inside.browser.close();
    };

    await test.step('left at once, it leaves nothing behind', async () => {
      for (let i = 0; i < 4; i++) {
        await enter();
        await page.waitForTimeout(i * 150);
        await page.locator('.device-page button').first().click();
      }
      await expect.poll(async () => (await readdir(join(app.folder, 'device-page')).catch(() => [])).length, { timeout: 20_000 }).toBe(0);
    });

    await test.step('a name the network does not know leads back to the address', async () => {
      await printer.become('page-renamed');
      await enter();
      await expect(address).toHaveText(`http://${printer.address}/sleep`, { timeout: 30_000 });
      await title('Sleep');
      await leave();
    });

    await test.step('a certificate nobody vouches for is accepted once', async () => {
      await printer.become('page-secure');
      await enter();
      await page.getByRole('button', { name: 'Open the page', exact: true }).click({ timeout: 30_000 });
      await expect(address).toHaveText(/^https:\/\/127\.0\.0\.1:\d+\/$/, { timeout: 30_000 });
      await expect(page.locator('.device-page .message')).toHaveCount(0);
      await title('Simulated printer');
      await leave();
      await enter();
      await expect(address).toHaveText(/^https:/, { timeout: 30_000 });
      await title('Simulated printer');
      await leave();
    });

    await test.step('the question for a password can be seen', async () => {
      await printer.become('page-password');
      await enter();
      await expect(page.locator('.device-page-waiting')).toBeEmpty({ timeout: 30_000 });
      await expect(page.locator('.device-page .message')).toHaveCount(0);
      await expect(address).toHaveText(`http://${printer.address}/`);
      await leave();
    });

    await test.step('a printer switched off is said so', async () => {
      await printer.become('offline');
      await enter();
      await expect(page.locator('.device-page .message')).toBeVisible({ timeout: 40_000 });
    });
    expect(app.problems).toEqual([]);
  } finally {
    await app.stopAndForget();
    await printer.stop();
  }
});
