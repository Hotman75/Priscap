import { useEffect, useState } from 'react';
import type { Bridge, PrintRequest } from '../../bridge';

/** The pictures of the preview go first, and leafing through quickly asks for a single estimate. */
const pause = 200;

/** A share of the ink of the sheet, or what keeps it from being known. */
export type InkGain = number | 'measuring' | null;

/**
 * What saving ink holds back on the sheet in sight.
 * @param request The same object as long as nothing changes. Null when there is nothing to measure.
 * @param isReady False while the preview of the request is being made: the estimate waits for it.
 */
export function useInkGain(bridge: Bridge, request: PrintRequest | null, sheet: number, isReady: boolean): InkGain {
  const [measured, setMeasured] = useState<{ request: PrintRequest; sheet: number; percent: number | null } | null>(null);

  useEffect(() => {
    if (!request) return setMeasured(null);
    if (!isReady) return;
    const abort = new AbortController();
    const keep = (percent: number | null) => {
      if (!abort.signal.aborted) setMeasured({ request, sheet, percent });
    };
    // An estimate that fails is not worth a message: the preview has its own.
    const timer = setTimeout(() => {
      bridge.call('print.inkGain', { print: request, sheet }, abort.signal).then(({ percent }) => keep(percent), () => keep(null));
    }, pause);
    return () => {
      clearTimeout(timer);
      abort.abort();
    };
  }, [bridge, request, sheet, isReady]);

  if (!request) return null;
  return measured?.request === request && measured.sheet === sheet ? measured.percent : 'measuring';
}
