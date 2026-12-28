import { useEffect, useState } from 'react';
import { type Bridge, BridgeError, type PrintChoices, type PrintOffer } from '../../bridge';
import { adaptTo } from './choices';

export interface Choices {
  /** Null until the printer has said what it can do. */
  offer: PrintOffer | null;
  choices: PrintChoices | null;
  failure: BridgeError | null;
  change(part: Partial<PrintChoices>): void;
  /** Asks the printer again. */
  retry(): void;
}

interface Offered {
  printerId: string;
  offer: PrintOffer;
}

/**
 * @param printerId Null as long as nothing is to be asked.
 * @param documentId The pages and the copies are chosen for one document; the rest stays for the next.
 */
export function useChoices(bridge: Bridge, printerId: string | null, documentId: string | null): Choices {
  const [offered, setOffered] = useState<Offered | null>(null);
  const [choices, setChoices] = useState<PrintChoices | null>(null);
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [attempt, setAttempt] = useState(0);
  const isKnown = offered !== null && offered.printerId === printerId;

  useEffect(() => setChoices((all) => all && { ...all, pages: '', copies: 1 }), [documentId]);

  useEffect(() => {
    if (!printerId || isKnown) return;
    const abort = new AbortController();
    setFailure(null);
    bridge.call('print.offer', { id: printerId }, abort.signal).then(
      (offer) => {
        if (abort.signal.aborted) return;
        setOffered({ printerId, offer });
        setChoices((previous) => adaptTo(offer, previous));
      },
      (error) => {
        if (!abort.signal.aborted) setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected'));
      },
    );
    return () => abort.abort();
  }, [bridge, printerId, isKnown, attempt]);

  return {
    offer: isKnown ? offered.offer : null,
    choices: isKnown ? choices : null,
    failure,
    change: (part) => setChoices((all) => all && { ...all, ...part }),
    retry: () => setAttempt((count) => count + 1),
  };
}
