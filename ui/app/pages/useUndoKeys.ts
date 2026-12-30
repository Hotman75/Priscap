import { useEffect, useRef } from 'react';

const isTyping = (target: EventTarget | null) => target instanceof HTMLElement && target.matches('input[type="text"], input[type="password"], textarea');

const isAsking = (target: EventTarget | null) => target instanceof HTMLElement && target.closest('[role="dialog"], [role="alertdialog"]') !== null;

/** Ctrl+Z, and Ctrl+Y or Ctrl+Shift+Z. A text being typed keeps its own. */
export function useUndoKeys(isOn: boolean, onUndo: () => void, onRedo: () => void) {
  const latest = useRef({ onUndo, onRedo });
  latest.current = { onUndo, onRedo };

  useEffect(() => {
    if (!isOn) return;
    const press = (event: KeyboardEvent) => {
      if (!event.ctrlKey || event.altKey || isTyping(event.target) || isAsking(event.target)) return;
      const key = event.key.toLowerCase();
      if (key !== 'z' && key !== 'y') return;
      event.preventDefault();
      if (key === 'y' || event.shiftKey) latest.current.onRedo();
      else latest.current.onUndo();
    };
    window.addEventListener('keydown', press);
    return () => window.removeEventListener('keydown', press);
  }, [isOn]);
}
