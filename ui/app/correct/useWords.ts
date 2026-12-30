import { useEffect, useState } from 'react';
import { type Bridge, BridgeError, type PageDesk, type PageWords, type WorkPage } from '../../bridge';

export interface Words {
  /** Those of this page, perhaps from before the last change. Null until they are known. */
  words: PageWords | null;
  failure: BridgeError | null;
  retry(): void;
}

/** The words of a page and where they stand. Read again each time the page looks different. */
export function useWords(bridge: Bridge, desk: PageDesk, { id, large }: WorkPage): Words {
  const [known, setKnown] = useState<{ page: number; words: PageWords } | null>(null);
  const [failed, setFailed] = useState<{ page: number; failure: BridgeError } | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const giveUp = new AbortController();
    bridge.call('pages.words', { desk, page: id }, giveUp.signal).then(
      (words) => {
        if (giveUp.signal.aborted) return;
        setKnown({ page: id, words });
        setFailed(null);
      },
      (error) => {
        if (giveUp.signal.aborted) return;
        setFailed({ page: id, failure: error instanceof BridgeError ? error : new BridgeError('error.unexpected') });
      },
    );
    return () => giveUp.abort();
  }, [bridge, desk, id, large, attempt]);

  return {
    words: known?.page === id ? known.words : null,
    failure: failed?.page === id ? failed.failure : null,
    retry: () => {
      setFailed(null);
      setAttempt((count) => count + 1);
    },
  };
}
