import { useEffect, useState } from 'react';
import { type Bridge, BridgeError, type ScanChoices, type ScanOffer } from '../../bridge';
import { adaptTo } from './choices';

export interface ScanSettings {
  /** Null until the scanner has said what it can do. */
  offer: ScanOffer | null;
  choices: ScanChoices | null;
  failure: BridgeError | null;
  change(part: Partial<ScanChoices>): void;
  /** Asks the scanner again. */
  retry(): void;
}

/** @param printerId Null as long as nothing is to be asked. */
export function useScanChoices(bridge: Bridge, printerId: string | null): ScanSettings {
  const [offered, setOffered] = useState<{ printerId: string; offer: ScanOffer } | null>(null);
  const [choices, setChoices] = useState<ScanChoices | null>(null);
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [attempt, setAttempt] = useState(0);
  const offer = offered !== null && offered.printerId === printerId ? offered.offer : null;
  const isKnown = offer !== null;

  useEffect(() => {
    setFailure(null);
    if (!printerId || isKnown) return;
    const abort = new AbortController();
    bridge.call('scan.offer', { id: printerId }, abort.signal).then(
      (answer) => {
        if (abort.signal.aborted) return;
        setOffered({ printerId, offer: answer });
        setChoices((previous) => adaptTo(answer, previous ?? answer.defaults));
      },
      (error) => {
        if (!abort.signal.aborted) setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected'));
      },
    );
    return () => abort.abort();
  }, [bridge, printerId, isKnown, attempt]);

  return {
    offer,
    choices: offer && choices,
    failure,
    change: (part) => offer && setChoices((all) => all && adaptTo(offer, { ...all, ...part })),
    retry: () => setAttempt((count) => count + 1),
  };
}
