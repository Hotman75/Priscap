import { useEffect, useState } from 'react';
import { type Bridge, BridgeError, type PrintPreview, type PrintRequest } from '../../bridge';

/** Typing or stepping quickly asks for a single preview. */
const pause = 150;

export interface Preview {
  /** Of the latest choices once made; until then, the one before. */
  preview: PrintPreview | null;
  isCurrent: boolean;
  failure: BridgeError | null;
}

interface Made {
  request: PrintRequest;
  preview: PrintPreview | null;
  failure: BridgeError | null;
}

/** @param request The same object as long as nothing changes. */
export function usePreview(bridge: Bridge, request: PrintRequest | null): Preview {
  const [made, setMade] = useState<Made | null>(null);

  useEffect(() => {
    if (!request) return setMade(null);
    const abort = new AbortController();
    const timer = setTimeout(() => {
      bridge.call('print.preview', request, abort.signal).then(
        (preview) => {
          if (!abort.signal.aborted) setMade({ request, preview, failure: null });
        },
        (error) => {
          if (abort.signal.aborted) return;
          const failure = error instanceof BridgeError ? error : new BridgeError('error.unexpected');
          setMade((last) => ({ request, preview: last?.preview ?? null, failure }));
        },
      );
    }, pause);
    return () => {
      clearTimeout(timer);
      abort.abort();
    };
  }, [bridge, request]);

  const isSameDocument = made?.request.documentId === request?.documentId;
  const isLatest = made !== null && made.request === request;
  return {
    preview: isSameDocument ? (made?.preview ?? null) : null,
    isCurrent: isLatest && !made.failure,
    failure: isLatest ? made.failure : null,
  };
}
