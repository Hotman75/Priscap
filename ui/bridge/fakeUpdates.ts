import type { UpdateState } from './contract.generated';
import type { Handlers, Send } from './fakeCore';

const offer = {
  version: '0.2.0',
  size: 24_000_000,
  english: ['The ink of each print is shown.', 'The cartridge reference is copied in one click.', 'A jammed feeder is explained better.'],
  french: ['L’encre de chaque impression est affichée.', 'La référence de la cartouche se copie d’un geste.', 'Le chargeur bloqué est mieux expliqué.'],
};

const rest: UpdateState = {
  source: 'releases', stage: 'idle', lastCheck: Date.now() - 60_000, offer: null, received: 0, problem: null, isAnnounced: false, isJustInstalled: false,
};

const scenarios: Readonly<Record<string, Partial<UpdateState>>> = {
  none: { source: 'none', lastCheck: null },
  store: { source: 'store', lastCheck: null },
  never: { lastCheck: null },
  available: { stage: 'available', offer, isAnnounced: true },
  downloading: { stage: 'downloading', offer, received: 9_000_000 },
  waiting: { stage: 'waiting', offer, received: offer.size },
  installing: { stage: 'installing', offer, received: offer.size },
  installed: { isJustInstalled: true },
  untrusted: { stage: 'available', offer, problem: 'untrusted' },
  downloadFailed: { stage: 'available', offer, problem: 'downloadFailed' },
  installFailed: { stage: 'available', offer, problem: 'installFailed' },
  checkFailed: { problem: 'checkFailed' },
};

type UpdateHandlers = Pick<Handlers, Extract<keyof Handlers, `updates.${string}`>>;

/** An app that has, or not, a newer version waiting for it. */
export function fakeUpdates(scenario: string | null, send: Send): UpdateHandlers {
  let state: UpdateState = { ...rest, ...scenarios[scenario ?? ''] };
  const turn = (part: Partial<UpdateState>) => () => {
    state = { ...state, ...part };
    send('updates.changed', state);
    return {};
  };

  return {
    'updates.read': () => state,
    'updates.check': turn({ stage: 'available', offer, problem: null, lastCheck: Date.now() }),
    'updates.postpone': turn({ isAnnounced: false }),
    'updates.install': turn({ stage: 'downloading', received: 9_000_000, problem: null }),
    'updates.cancel': turn({ stage: 'available', received: 0 }),
    'updates.dismiss': turn({ problem: null, isJustInstalled: false, isAnnounced: false }),
  };
}
