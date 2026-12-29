import { type RefObject, useEffect } from 'react';

/**
 * When the focused button goes away, the keyboard goes on from the screen it was in, not from the
 * top of the window. Nothing moves before the user has focused something.
 */
export function useKeptFocus(screen: RefObject<HTMLElement | null>) {
  useEffect(() => {
    if (!screen.current) return;
    let last: Element | null = null;
    const remember = ({ target }: FocusEvent) => {
      last = target instanceof Element ? target : null;
    };
    const observer = new MutationObserver(() => {
      if (last && !last.isConnected && document.activeElement === document.body) screen.current?.focus();
    });
    document.addEventListener('focusin', remember);
    // The messages over the screen too.
    observer.observe(screen.current.parentElement ?? screen.current, { childList: true, subtree: true });
    return () => {
      document.removeEventListener('focusin', remember);
      observer.disconnect();
    };
  }, [screen]);
}
