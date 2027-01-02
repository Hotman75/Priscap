import { useCallback, useEffect, useState } from 'react';
import type { BridgeError, BuyingGuide, ReferenceNoted, SupplyChoice } from '../../bridge';
import { usePrinters } from '../printers/printers';
import { failureOf } from '../printers/useAction';

/** What to ask for in a shop. What was read stays on screen while it is read again. */
export function useBuyingGuide(printerId: string) {
  const { bridge } = usePrinters();
  const [guide, setGuide] = useState<BuyingGuide>();
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [isReading, setReading] = useState(true);
  const [turn, setTurn] = useState(0);

  useEffect(() => {
    const asked = new AbortController();
    setReading(true);
    bridge.call('printers.buyingGuide', { id: printerId }, asked.signal).then(
      (read) => {
        if (asked.signal.aborted) return;
        setGuide(read);
        setFailure(null);
        setReading(false);
      },
      (error: unknown) => {
        if (asked.signal.aborted) return;
        setFailure(failureOf(error));
        setReading(false);
      },
    );
    return () => asked.abort();
  }, [bridge, printerId, turn]);

  const readAgain = useCallback(() => setTurn((count) => count + 1), []);
  /** Shows at once what was just saved: the old reference must not be copied while the printer is read again. */
  const noteNow = useCallback((references: readonly ReferenceNoted[]) => {
    const change = (choice: SupplyChoice): SupplyChoice => {
      const saved = references.find(({ key }) => key === choice.key);
      return saved ? { ...choice, reference: saved.reference, notedAt: saved.reference ? Date.now() : null } : choice;
    };
    setGuide((read) => read && { ...read, cartridges: read.cartridges.map(change), drums: read.drums.map(change) });
  }, []);
  return { guide, failure, isReading, readAgain, noteNow };
}
