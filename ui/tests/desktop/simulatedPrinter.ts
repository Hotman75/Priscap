import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { mkdtemp, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const executable = process.env.SIM_EXE;

/** The simulator of printers, on free ports of this machine. */
export class SimulatedPrinter {
  /** @param folder Where every page it receives is written. */
  private constructor(readonly address: string, readonly folder: string, private readonly control: string, private readonly end: () => Promise<void>) {}

  /** @param device "hp": prints, and scans from its glass. "scanner": three sheets wait in its feeder. */
  static async start(device: 'hp' | 'scanner' = 'hp'): Promise<SimulatedPrinter> {
    if (!executable) throw new Error('Set SIM_EXE to the path of the built simulator.');
    const folder = await mkdtemp(join(tmpdir(), 'printer-app-sim-'));
    const options = ['control', 'printer', 'hp', 'scanner'].flatMap((name) => [`--${name}-port`, '0']);
    const process = spawn(executable, [...options, '--output', folder, '--duration', '120'], { stdio: 'ignore' });
    const exit = once(process, 'exit');
    const list = join(folder, 'simulator.json');
    for (let attempt = 0; ; attempt++) {
      try {
        const { control, ...ports } = JSON.parse(await readFile(list, 'utf8')) as Record<'hp' | 'scanner' | 'control', number>;
        return new SimulatedPrinter(`127.0.0.1:${ports[device]}`, folder, `http://127.0.0.1:${control}`, async () => {
          process.kill();
          await exit;
          await rm(folder, { recursive: true, force: true, maxRetries: 20, retryDelay: 250 });
        });
      } catch (error) {
        if (attempt === 60) {
          process.kill();
          throw error;
        }
        await new Promise((resolve) => setTimeout(resolve, 250));
      }
    }
  }

  async become(scenario: string): Promise<void> {
    const answer = await fetch(`${this.control}/scenario/hp/${scenario}`, { method: 'POST' });
    if (!answer.ok) throw new Error(`The simulator refused "${scenario}": ${answer.status}.`);
  }

  stop(): Promise<void> {
    return this.end();
  }
}
