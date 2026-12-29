import { useCallback, useEffect, useState } from 'react';

const shownFor = 3000;

/** Puts a text on the clipboard, and tells for a moment that it is there. A failure is told until the next try. */
export function useClipboard() {
  const [state, setState] = useState<'done' | 'failed'>();

  useEffect(() => {
    if (state !== 'done') return;
    const timer = setTimeout(() => setState(undefined), shownFor);
    return () => clearTimeout(timer);
  }, [state]);

  const put = (text: string) =>
    navigator.clipboard.writeText(text).then(
      () => setState('done'),
      () => setState('failed'),
    );
  const forget = useCallback(() => setState(undefined), []);
  return { state, put, forget };
}
