import { type ChildProcess, spawn } from 'node:child_process';
import { mkdtemp, rm } from 'node:fs/promises';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { type Browser, chromium, type Page } from '@playwright/test';

const executable = process.env.APP_EXE;

function freePort(): Promise<number> {
  return new Promise((resolve) => {
    const server = createServer().listen(0, '127.0.0.1', () => {
      const { port } = server.address() as { port: number };
      server.close(() => resolve(port));
    });
  });
}

/** Starts the real program on its own data folder, and drives its web view. */
export class RealApp {
  problems: string[] = [];
  page!: Page;
  #process!: ChildProcess;
  #browser!: Browser;
  #port!: number;

  private constructor(readonly folder: string) {}

  static async start(folder?: string): Promise<RealApp> {
    if (!executable) throw new Error('Set APP_EXE to the path of the built program.');
    const app = new RealApp(folder ?? (await mkdtemp(join(tmpdir(), 'printer-app-'))));
    const port = (app.#port = await freePort());
    app.#process = spawn(executable, ['--data', app.folder], {
      env: { ...process.env, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${port}` },
    });
    try {
      await app.#open(port);
    } catch (error) {
      app.#process.kill();
      throw error;
    }
    return app;
  }

  get processId(): number {
    return this.#process.pid!;
  }

  async #open(port: number): Promise<void> {
    this.#browser = await connect(port);
    const context = this.#browser.contexts()[0]!;
    this.page = context.pages()[0] ?? (await context.waitForEvent('page'));
    this.page.on('console', (message) => message.type() === 'error' && this.problems.push(message.text()));
    this.page.on('pageerror', (error) => this.problems.push(error.message));
    // The theme must come from the app, not from the test tool.
    await this.page.emulateMedia({ colorScheme: null });
    // A reload during the first navigation would never end: the two would cancel each other.
    await this.page.waitForURL('https://app.example/**', { waitUntil: 'load' });
    // Loaded again, so that nothing said during the first load is missed.
    await this.page.reload();
  }

  /** Crashes the page, as a fault of the web view would, then finds the page that replaces it. */
  async crashPage(): Promise<Page> {
    const session = await this.page.context().newCDPSession(this.page);
    void session.send('Page.crash').catch(() => {});
    await this.page.waitForEvent('crash');
    await this.#browser.close();
    this.#browser = await connect(this.#port);
    return this.#browser.contexts()[0]!.pages()[0]!;
  }

  /** Opens the program again on the same folder. @returns its exit code. */
  openAgain(): Promise<number | null> {
    return new Promise((resolve) => spawn(executable!, ['--data', this.folder]).once('exit', resolve));
  }

  async stop(): Promise<void> {
    const running = this.#process.exitCode === null && this.#process.signalCode === null;
    const closed = running ? new Promise((resolve) => this.#process.once('exit', resolve)) : undefined;
    await this.#browser.close();
    this.#process.kill();
    await closed;
  }

  async stopAndForget(): Promise<void> {
    await this.stop();
    // The web view releases its files a moment after the program.
    await rm(this.folder, { recursive: true, force: true, maxRetries: 20, retryDelay: 250 });
  }
}

async function connect(port: number): Promise<Browser> {
  for (let attempt = 0; ; attempt++) {
    try {
      return await chromium.connectOverCDP(`http://127.0.0.1:${port}`);
    } catch (error) {
      if (attempt === 60) throw error;
      await new Promise((resolve) => setTimeout(resolve, 250));
    }
  }
}
