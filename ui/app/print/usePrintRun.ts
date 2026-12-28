import { useEffect, useState } from 'react';
import type { Bridge, PrintRun } from '../../bridge';

/** The print in progress, or the last one until it is put away. */
export function usePrintRun(bridge: Bridge): PrintRun | null {
  const [run, setRun] = useState<PrintRun | null>(null);

  useEffect(() => {
    let isTold = false;
    const stop = bridge.on('print.changed', (activity) => {
      isTold = true;
      setRun(activity.run);
    });
    // After a reload, a print may be under way. What was told since is newer.
    bridge.call('print.read', {}).then(
      (activity) => {
        if (!isTold) setRun(activity.run);
      },
      () => {},
    );
    return () => {
      isTold = true;
      stop();
    };
  }, [bridge]);

  return run;
}

const ends: ReadonlySet<PrintRun['stage']> = new Set(['completed', 'canceled', 'aborted', 'unknown', 'failed']);

export const isOver = ({ stage }: PrintRun) => ends.has(stage);
