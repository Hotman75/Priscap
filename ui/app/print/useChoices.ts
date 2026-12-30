import { useCallback, useEffect, useMemo, useState } from 'react';
import { type Bridge, BridgeError, type InkSavingChoice, type PrintChoices, type PrintOffer } from '../../bridge';
import { adaptTo } from './choices';

export interface Choices {
  /** Null until the printer has said what it can do. */
  offer: PrintOffer | null;
  choices: PrintChoices | null;
  failure: BridgeError | null;
  change(part: Partial<PrintChoices>): void;
  /** Back to the ink wanted for every print. */
  resetInk(): void;
  /** Asks the printer again. */
  retry(): void;
}

const startingWith = (offer: PrintOffer, inkSaving: InkSavingChoice): PrintOffer => ({ ...offer, defaults: { ...offer.defaults, inkSaving } });

interface Offered {
  printerId: string;
  offer: PrintOffer;
}

/**
 * @param printerId Null as long as nothing is to be asked.
 * @param origin The pages are chosen for one document, which stays the same while its words are corrected.
 * @param batch The copies and the ink are kept when a document joins the others. The rest stays for the next ones.
 * @param inkSaving What the user wants for every print, unless told otherwise beside the preview.
 */
export function useChoices(bridge: Bridge, printerId: string | null, origin: string | null, batch: number, inkSaving: InkSavingChoice): Choices {
  const [offered, setOffered] = useState<Offered | null>(null);
  const [chosen, setChosen] = useState<PrintChoices | null>(null);
  /** Null to follow what is wanted for every print. */
  const [ownInkSaving, setOwnInkSaving] = useState<InkSavingChoice | null>(null);
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [attempt, setAttempt] = useState(0);
  const offer = useMemo(() => offered && startingWith(offered.offer, inkSaving), [offered, inkSaving]);
  const choices = useMemo(() => chosen && { ...chosen, inkSaving: ownInkSaving ?? inkSaving }, [chosen, ownInkSaving, inkSaving]);
  const isKnown = offered !== null && offered.printerId === printerId;

  const resetInk = useCallback(() => setOwnInkSaving(null), []);
  useEffect(() => {
    setChosen((all) => all && { ...all, pages: '' });
  }, [origin]);
  useEffect(() => {
    setChosen((all) => all && { ...all, copies: 1 });
    resetInk();
  }, [batch, resetInk]);

  useEffect(() => {
    if (!printerId || isKnown) return;
    const abort = new AbortController();
    setFailure(null);
    bridge.call('print.offer', { id: printerId }, abort.signal).then(
      (offer) => {
        if (abort.signal.aborted) return;
        setOffered({ printerId, offer });
        setChosen((previous) => adaptTo(offer, previous));
      },
      (error) => {
        if (!abort.signal.aborted) setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected'));
      },
    );
    return () => abort.abort();
  }, [bridge, printerId, isKnown, attempt]);

  return {
    offer: isKnown ? offer : null,
    choices: isKnown ? choices : null,
    failure,
    change: (part) => {
      setChosen((all) => all && { ...all, ...part });
      if (part.inkSaving) setOwnInkSaving(part.inkSaving === inkSaving ? null : part.inkSaving);
    },
    resetInk,
    retry: () => setAttempt((count) => count + 1),
  };
}
