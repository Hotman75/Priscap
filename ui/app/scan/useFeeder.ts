import { useEffect, useState } from 'react';
import type { Bridge, FeederContent } from '../../bridge';

const pause = 4000;

/** Whether sheets wait in the feeder. Looked at now and then, as long as the answer is of use. */
export function useFeeder(bridge: Bridge, printerId: string | null): FeederContent {
  const [known, setKnown] = useState<{ printerId: string; content: FeederContent } | null>(null);

  useEffect(() => {
    if (!printerId) return;
    const abort = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    const look = async () => {
      let content: FeederContent = 'unknown';
      try {
        content = (await bridge.call('scan.feeder', { id: printerId }, abort.signal)).content;
      } catch {
        // The scan itself will say what is wrong.
      }
      if (abort.signal.aborted) return;
      setKnown({ printerId, content });
      timer = setTimeout(() => void look(), pause);
    };
    void look();
    return () => {
      abort.abort();
      clearTimeout(timer);
    };
  }, [bridge, printerId]);

  return known !== null && known.printerId === printerId ? known.content : 'unknown';
}
