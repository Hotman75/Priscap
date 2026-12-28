import { useCallback, useEffect, useState } from 'react';
import type { Bridge, UnfinishedScan } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

export interface Unfinished {
  scans: readonly UnfinishedScan[];
  action: Action;
  resume(id: string): void;
  discard(id: string): void;
}

/** The scans that were never saved. @param isAsked Only while the desk is empty: one of them could take its place. */
export function useUnfinished(bridge: Bridge, isAsked: boolean): Unfinished {
  const [scans, setScans] = useState<readonly UnfinishedScan[]>([]);
  const action = useAction();
  const { run } = action;

  const read = useCallback(async () => setScans((await bridge.call('unfinished.read', {})).scans), [bridge]);
  useEffect(() => {
    if (isAsked) read().catch(() => {});
  }, [isAsked, read]);

  const settle = (command: 'unfinished.resume' | 'unfinished.discard', id: string) => {
    if (action.isRunning) return;
    void run(async () => {
      await bridge.call(command, { id });
      await read();
    });
  };

  return {
    scans: isAsked ? scans : [],
    action,
    resume: (id) => settle('unfinished.resume', id),
    discard: (id) => settle('unfinished.discard', id),
  };
}
