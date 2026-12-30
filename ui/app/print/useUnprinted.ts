import { useEffect, useRef, useState } from 'react';
import type { PrintRun } from '../../bridge';
import type { Correction } from './useCorrection';
import { isOver } from './usePrintRun';

export interface Unprinted {
  /** Something is about to throw corrections away: the user has to agree. `printing` while they are on their way to the paper. */
  asking: 'unprinted' | 'printing' | null;
  agree(): void;
  keep(): void;
}

interface Guard extends Unprinted {
  /** Does it at once, unless corrections would be lost. @param id The only document that goes away. All of them without it. */
  before(act: () => void, id?: string): void;
  /** The printer took what is open. */
  noteSent(): void;
}

/** Corrections only live in the app until they are printed: they never go away without a word. */
export function useUnprinted(correction: Correction, run: PrintRun | null): Guard {
  const [waiting, setWaiting] = useState<{ act(): void; look: string } | null>(null);
  /** @property after The print that was there before it. */
  const [sent, setSent] = useState<{ look: string; after: string | null } | null>(null);
  const printed = useRef<string | null>(null);

  useEffect(() => {
    if (!sent || !run || run.id === sent.after || !isOver(run)) return;
    if (run.stage === 'completed') {
      printed.current = sent.look;
      // Nothing is left to lose: the question would no longer be true.
      setWaiting((asked) => (asked?.look === sent.look ? null : asked));
    }
    setSent(null);
  }, [sent, run]);

  return {
    asking: waiting && (waiting.look === sent?.look ? 'printing' : 'unprinted'),
    agree: () => {
      setWaiting(null);
      waiting?.act();
    },
    keep: () => setWaiting(null),
    before: (act, id) => {
      const look = correction.atRisk(id);
      if (look === null || look === printed.current) act();
      else setWaiting({ act, look });
    },
    noteSent: () => {
      const look = correction.held();
      setSent(look === null ? null : { look, after: run?.id ?? null });
    },
  };
}
