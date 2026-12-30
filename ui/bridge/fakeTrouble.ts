import type { TroubleCause, TroubleFinding, TroubleStep } from './contract.generated';
import type { Handlers } from './fakeCore';
import { BridgeError } from './client';
import { Unanswered } from './unanswered';

type TroubleHandlers = Pick<Handlers, Extract<keyof Handlers, `trouble.${string}`>>;

const fine: TroubleFinding = { outcome: 'fine', note: null, cause: null, queue: null, document: null, others: null };
const by = (cause: TroubleCause, part: Partial<TroubleFinding> = {}): TroubleFinding => ({ ...fine, outcome: 'cause', cause, ...part });

const queue = 'HP Officejet 5740 (office)';
const others = ['School calendar.pdf', 'Train ticket.pdf'];
const blocked = by('documentBlocked', { queue, others, document: { number: 4, name: 'Water bill.pdf', sent: 1 } });

/** Chosen in the address of the page: `?trouble=blocked`. */
const scenarios: Readonly<Record<string, Partial<Record<TroubleStep, TroubleFinding>>>> = {
  noNetwork: { network: by('noNetwork') },
  off: { printer: by('noAnswer') },
  message: { message: by('printerMessage') },
  serviceStopped: { queue: by('serviceStopped') },
  paused: { queue: by('queuePaused', { queue, others: others.slice(1) }) },
  blocked: { queue: blocked },
  blockedAlone: { queue: { ...blocked, others: [], document: { number: 4, name: '', sent: 1 } } },
  held: { queue: by('documentHeld', { queue, others: [], document: { number: 5, name: 'School calendar.pdf', sent: 2 } }) },
  pausedDocument: { queue: by('documentPaused', { queue, others: others.slice(1), document: { number: 5, name: 'School calendar.pdf', sent: 2 } }) },
  waiting: { queue: { ...fine, outcome: 'skipped', note: 'stillWaiting' } },
  refused: { queue: blocked },
  late: { queue: by('queuePaused', { queue, others: others.slice(1) }) },
  stuck: { queue: by('deletionStuck', { queue, others }) },
  offline: { windows: by('markedOffline', { queue, others: [] }) },
  oldAddress: { windows: by('oldAddress', { queue, others: [] }) },
  notInSystem: { queue: { ...fine, outcome: 'skipped', note: 'notInSystem' }, windows: { ...fine, outcome: 'skipped', note: 'notInSystem' } },
  untold: { message: { ...fine, outcome: 'skipped', note: 'untold' } },
  unread: { queue: { ...fine, outcome: 'skipped', note: 'unread' }, windows: { ...fine, outcome: 'skipped', note: 'unread' } },
  moved: { printer: { ...fine, note: 'addressChanged' } },
};

/** A system whose print queues are, or not, in trouble. */
export function fakeTrouble(scenario: string | null): TroubleHandlers {
  let isRepaired = false;
  return {
    'trouble.check': ({ step }) => {
      if (scenario === 'looking' && step === 'printer') throw new Unanswered();
      const found = scenarios[scenario ?? '']?.[step];
      if (!isRepaired) return found ?? fine;
      return { ...fine, others: found?.others?.length ? found.others : null };
    },
    'trouble.repair': () => {
      if (scenario === 'refused') return { outcome: 'refused' };
      if (scenario === 'late') return { outcome: 'late' };
      isRepaired = true;
      return { outcome: 'done' };
    },
    'trouble.undo': () => {
      isRepaired = false;
      return { outcome: 'done' };
    },
    'trouble.report': () => {
      if (scenario === 'noBrowser') throw new BridgeError('error.browserNotOpened');
      return {};
    },
  };
}
