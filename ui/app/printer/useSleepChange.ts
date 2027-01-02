import { useCallback, useState } from 'react';
import type { BridgeError, SettingChange } from '../../bridge';
import { usePrinters } from '../printers/printers';
import { useAction } from '../printers/useAction';

export interface SleepChange {
  /** Null before the first one, and while another is on its way. */
  last: { to: number; came: SettingChange | null } | null;
  isRunning: boolean;
  /** Nothing was sent. */
  failure: BridgeError | null;
  change(to: number): void;
  /** What came of it is no longer worth showing. */
  forget(): void;
}

/** Sets after how long the printer goes to sleep. @param onDone told of what came of it, once the printer was read again. */
export function useSleepChange(printerId: string, onDone: (came: SettingChange) => void): SleepChange {
  const { bridge } = usePrinters();
  const { isRunning, failure, run } = useAction();
  const [last, setLast] = useState<SleepChange['last']>(null);

  const change = useCallback(
    (to: number) => {
      setLast({ to, came: null });
      void run(async () => {
        const came = await bridge.call('printers.setSleep', { id: printerId, minutes: to });
        setLast({ to, came });
        onDone(came);
      });
    },
    [bridge, printerId, run, onDone],
  );

  const forget = useCallback(() => setLast(null), []);

  return { last, isRunning, failure, change, forget };
}
