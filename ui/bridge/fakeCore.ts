import iconUrl from '../../assets/app.svg?url';
import { BridgeError } from './client';
import type { AppSettings, Commands, Events } from './contract.generated';
import { fakeDevicePage } from './fakeDevicePage';
import { fakePhone } from './fakePhone';
import { fakePrinters } from './fakePrinters';
import { type FakeDocuments, fakePrinting } from './fakePrinting';
import { fakeScanning } from './fakeScanning';
import { fakeTrouble } from './fakeTrouble';
import { fakeUpdates } from './fakeUpdates';
import { fakeUpkeep } from './fakeUpkeep';
import { Unanswered } from './unanswered';
import type { Transport } from './transport';

export type Handlers = { [N in keyof Commands]: (request: Commands[N]['request']) => Commands[N]['response'] };

export type Send = <N extends keyof Events>(name: N, data: Events[N]) => void;

/** Stands in for the core when the interface is opened in an ordinary browser. Never shipped. */
export function fakeCore(initial: AppSettings = { theme: 'system', language: 'system', inkSaving: 'none', updateChecks: 'daily' }): Transport {
  let settings = initial;
  let receive: (message: unknown) => void = () => {};
  const address = new URLSearchParams(location.search);
  /** The real core takes its time: `slow` says how many milliseconds, and `slowed` for which command only. */
  const delay = Number(address.get('slow') ?? 0);
  const slowed = address.get('slowed');
  const answer = (message: unknown, name?: string) => (delay > 0 && (!slowed || slowed === name) ? setTimeout(() => receive(message), delay) : queueMicrotask(() => receive(message)));

  const send: Send = (name, data) => answer({ kind: 'event', name, data }, name);

  const dropped = new Map<string, string>();
  const documents: FakeDocuments = new Map();

  const handlers: Handlers = {
    ...fakePrinters(address.get('printers'), send),
    ...fakePrinting(address.get('print'), dropped, send, documents),
    ...fakeUpkeep(address.get('printers')),
    ...fakeScanning(address.get('scan'), send, documents),
    ...fakeTrouble(address.get('trouble')),
    ...fakeUpdates(address.get('updates'), send),
    ...fakePhone(address.get('phone'), dropped, send),
    ...fakeDevicePage(address.get('page'), send),
    'app.info': () => ({ name: 'Printer app', version: '0.0.0', repositoryUrl: 'https://repository.example', iconUrl }),
    'app.reportFailure': ({ details }) => {
      console.warn(details);
      return {};
    },
    'settings.read': () => settings,
    'settings.save': (next) => {
      settings = next;
      send('settings.changed', settings);
      return settings;
    },
  };

  return {
    send(message) {
      const { kind, id, name, data } = message as { kind: string; id: number; name: keyof Commands; data: never };
      if (kind !== 'request') return;
      try {
        answer({ kind: 'response', id, ok: true, data: handlers[name](data) }, name);
      } catch (error) {
        if (error instanceof Unanswered) return;
        if (!(error instanceof BridgeError)) throw error;
        answer({ kind: 'response', id, ok: false, error: { code: error.code, parameters: error.parameters } }, name);
      }
    },
    sendFiles: (token, files) => void dropped.set(token, files[0]!.name),
    listen: (next) => void (receive = next),
  };
}
