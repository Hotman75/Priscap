import iconUrl from '../../assets/app.svg?url';
import type { AppSettings, Commands } from './contract.generated';
import type { Transport } from './transport';

type Handlers = { [N in keyof Commands]: (request: Commands[N]['request']) => Commands[N]['response'] };

/** Stands in for the core when the interface is opened in an ordinary browser. Never shipped. */
export function fakeCore(initial: AppSettings = { theme: 'system', language: 'system' }): Transport {
  let settings = initial;
  let receive: (message: unknown) => void = () => {};
  const answer = (message: unknown) => queueMicrotask(() => receive(message));

  const handlers: Handlers = {
    'app.info': () => ({ name: 'Printer app', version: '0.0.0', repositoryUrl: 'https://repository.example', iconUrl }),
    'app.reportFailure': ({ details }) => {
      console.warn(details);
      return {};
    },
    'settings.read': () => settings,
    'settings.save': (next) => {
      settings = next;
      answer({ kind: 'event', name: 'settings.changed', data: settings });
      return settings;
    },
  };

  return {
    send(message) {
      const { kind, id, name, data } = message as { kind: string; id: number; name: keyof Commands; data: never };
      if (kind === 'request') answer({ kind: 'response', id, ok: true, data: handlers[name](data) });
    },
    listen: (next) => void (receive = next),
  };
}
