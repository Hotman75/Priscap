import { useEffect, useState } from 'react';
import type { Bridge, CleaningLevel, UpkeepState } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

export interface Upkeep {
  state: UpkeepState | null;
  /** What the last cleaning used. Nothing before one is finished. */
  used: readonly CleaningLevel[] | null;
  changing: Action;
  /** What the core knows, asked again if it could not be read. Nothing if it still cannot. */
  know(): Promise<UpkeepState | null>;
  /** @returns whether it worked, like the others. */
  begin(): Promise<boolean>;
  end(): Promise<boolean>;
  abandon(): Promise<boolean>;
  remind(isWanted: boolean): Promise<boolean>;
}

/** The cleanings of one printer, as the core counts them. */
export function useUpkeep(bridge: Bridge, id: string): Upkeep {
  const [state, setState] = useState<UpkeepState | null>(null);
  const [used, setUsed] = useState<readonly CleaningLevel[] | null>(null);
  const changing = useAction();

  useEffect(() => {
    const asked = new AbortController();
    bridge.call('upkeep.read', { id }, asked.signal).then(
      // What a button has done since is newer.
      (read) => !asked.signal.aborted && setState((known) => known ?? read),
      // The buttons tell the failure, if there is still one.
      () => {},
    );
    return () => asked.abort();
  }, [bridge, id]);

  return {
    state,
    used,
    changing,
    know: async () => {
      let known = state;
      if (!known) await changing.run(async () => setState((known = await bridge.call('upkeep.read', { id }))));
      return known;
    },
    begin: () => changing.run(async () => setState(await bridge.call('upkeep.beginCleaning', { id }))),
    end: () =>
      changing.run(async () => {
        const { levels, state: next } = await bridge.call('upkeep.endCleaning', { id });
        setUsed(levels);
        setState(next);
      }),
    abandon: () => changing.run(async () => setState(await bridge.call('upkeep.abandonCleaning', { id }))),
    remind: (isWanted) => changing.run(async () => setState(await bridge.call('upkeep.remind', { id, isWanted }))),
  };
}
