import { type ChildProcess, spawn } from 'node:child_process';
import { mkdtemp, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { type Browser, chromium, type Page } from '@playwright/test';

const executable = process.env.APP_EXE;

/** Where the web view writes the port it chose. */
const portFile = (folder: string) => join(folder, 'webview', 'EBWebView', 'DevToolsActivePort');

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
    // Left by a previous start on the same folder.
    await rm(portFile(app.folder), { force: true });
    app.#process = spawn(executable, ['--data', app.folder], {
      // Ignored when the tests run as administrator: the machine must then have the policy that ci.yml sets.
      env: { ...process.env, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: '--remote-debugging-port=0' },
    });
    try {
      await app.#open();
    } catch (error) {
      app.#process.kill();
      throw error;
    }
    return app;
  }

  get processId(): number {
    return this.#process.pid!;
  }

  async #open(): Promise<void> {
    this.#port = await this.#findPort();
    this.#browser = await connect(this.#port);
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

  async #findPort(): Promise<number> {
    // On a machine that has just started, the first web view can take more than half a minute.
    for (let attempt = 0; attempt < 360; attempt++) {
      if (this.#process.exitCode !== null) throw new Error(`The program closed by itself, with the code ${this.#process.exitCode}.`);
      const [port] = (await readFile(portFile(this.folder), 'utf8').catch(() => '')).split('\n');
      if (port) return Number(port);
      await new Promise((resolve) => setTimeout(resolve, 250));
    }
    throw new Error('The web view opened no port to be driven from.');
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
    await this.#webViewGone();
  }

  /** The web view ends a moment after the program: a new start on the same folder would join the old one. */
  async #webViewGone(): Promise<void> {
    for (let attempt = 0; attempt < 40; attempt++) {
      const answers = await fetch(`http://127.0.0.1:${this.#port}/json/version`).then(() => true, () => false);
      if (!answers) return;
      await new Promise((resolve) => setTimeout(resolve, 250));
    }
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
