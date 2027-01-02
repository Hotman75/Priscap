import { BridgeError } from './client';
import type { CleaningLevel, UpkeepState } from './contract.generated';
import type { Handlers } from './fakeCore';

type UpkeepHandlers = Pick<Handlers, 'upkeep.read' | 'upkeep.beginCleaning' | 'upkeep.endCleaning' | 'upkeep.abandonCleaning' | 'upkeep.remind'>;

const day = 24 * 60 * 60 * 1000;
const levels: readonly CleaningLevel[] = [
  { name: 'Black', colors: ['#000000'], before: 80, after: 78 },
  { name: 'Tri-color', colors: ['#00FFFF', '#FF00FF', '#FFFF00'], before: 60, after: 60 },
];

/** The cleanings of the stand-in core. `?printers=` chooses where they are. */
export function fakeUpkeep(scenario: string | null): UpkeepHandlers {
  let isCleaning = scenario === 'cleaningUnderWay';
  let recentCleanings = scenario === 'cleanedTwice' ? 2 : 0;
  let remindAt = scenario === 'testPageDue' ? Date.now() - 1000 : null;

  const read = (): UpkeepState => ({ isCleaning, recentCleanings, shouldWait: recentCleanings >= 2, remindAt });
  const write = () => {
    if (scenario === 'upkeepNotSaved') throw new BridgeError('error.storageFailed');
  };

  return {
    'upkeep.read': read,
    'upkeep.beginCleaning': () => {
      write();
      isCleaning = true;
      return read();
    },
    'upkeep.endCleaning': () => {
      write();
      const wasCleaning = isCleaning;
      isCleaning = false;
      if (wasCleaning) recentCleanings++;
      return { levels: wasCleaning && scenario !== 'cleaningUnmeasured' ? levels : [], state: read() };
    },
    'upkeep.abandonCleaning': () => {
      write();
      isCleaning = false;
      return read();
    },
    'upkeep.remind': ({ isWanted }) => {
      write();
      remindAt = isWanted ? Date.now() + day : null;
      return read();
    },
  };
}
