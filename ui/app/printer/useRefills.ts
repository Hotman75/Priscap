import { useCallback, useEffect, useState } from 'react';
import type { BridgeError, RefillGuide } from '../../bridge';
import { usePrinters } from '../printers/printers';
import { failureOf, useAction } from '../printers/useAction';

/** What may be left in the refilled cartridges. What was read stays on screen while it is read again. */
export function useRefills(printerId: string) {
  const { bridge } = usePrinters();
  const noting = useAction();
  const [guide, setGuide] = useState<RefillGuide>();
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [isReading, setReading] = useState(true);
  const [turn, setTurn] = useState(0);

  useEffect(() => {
    const asked = new AbortController();
    setReading(true);
    bridge
      .call('printers.refills', { id: printerId }, asked.signal)
      .then(
        (read) => {
          if (asked.signal.aborted) return;
          setGuide(read);
          setFailure(null);
        },
        (error: unknown) => {
          if (!asked.signal.aborted) setFailure(failureOf(error));
        },
      )
      .finally(() => {
        if (!asked.signal.aborted) setReading(false);
      });
    return () => asked.abort();
  }, [bridge, printerId, turn]);

  const readAgain = useCallback(() => setTurn((count) => count + 1), []);
  const note = async (key: string, isRefilled: boolean) => {
    if (await noting.run(() => bridge.call('printers.noteRefill', { id: printerId, key, isRefilled }))) readAgain();
  };
  return { guide, failure, isReading, readAgain, note, noting };
}
