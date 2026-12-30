import { useEffect, useState } from 'react';
import type { Bridge, TextLanguages } from '../../bridge';

/** What the text of the pages would be read in. Asked again when the user comes back: a language may have been added to Windows. */
export function useTextLanguages(bridge: Bridge, isWanted: boolean): TextLanguages | null {
  const [languages, setLanguages] = useState<TextLanguages | null>(null);

  useEffect(() => {
    if (!isWanted) return;
    let isGone = false;
    const read = () => {
      if (document.visibilityState === 'hidden') return;
      // Without an answer, saving tells what goes wrong.
      bridge.call('pages.textLanguages', {}).then(
        (next) => {
          if (!isGone) setLanguages(next);
        },
        () => {},
      );
    };
    read();
    window.addEventListener('focus', read);
    document.addEventListener('visibilitychange', read);
    return () => {
      isGone = true;
      window.removeEventListener('focus', read);
      document.removeEventListener('visibilitychange', read);
      setLanguages(null);
    };
  }, [bridge, isWanted]);

  return languages;
}
