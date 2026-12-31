import { useCallback, useEffect, useRef, useState } from 'react';
import type { Bridge, PhoneState } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

export interface Phone {
  /** Null until the core has told it. */
  state: PhoneState | null;
  /** The last thing asked, when it failed. */
  action: Action;
  /** Shows a new code, once the first went out. */
  renew(): void;
  remove(id: string): void;
  openNetworkSettings(): void;
}

/** Lets a phone in for as long as the screen that uses it is shown. */
export function usePhone(bridge: Bridge): Phone {
  const [state, setState] = useState<PhoneState | null>(null);
  const action = useAction();
  const { run } = action;
  /** How many times the core told the state by itself. */
  const told = useRef(0);
  const visit = useRef('');

  const open = useCallback(
    () =>
      void run(async () => {
        const id = visit.current;
        const before = told.current;
        const opened = await bridge.call('phone.open', { id });
        // What was announced meanwhile is newer.
        if (visit.current === id && told.current === before) setState(opened);
      }),
    [bridge, run],
  );

  useEffect(() => {
    // The core may hear that a visit ends before it hears that it starts.
    const id = crypto.randomUUID();
    visit.current = id;
    const stop = bridge.on('phone.changed', (next) => {
      // The end of a former visit.
      if (next.stage === 'off') return;
      told.current += 1;
      setState(next);
    });
    open();
    return () => {
      visit.current = '';
      stop();
      // The app may be closing.
      void bridge.call('phone.close', { id }).catch(() => {});
    };
  }, [bridge, open]);

  return {
    state,
    action,
    renew: open,
    remove: useCallback((id: string) => void run(() => bridge.call('phone.remove', { id })), [bridge, run]),
    openNetworkSettings: useCallback(() => void run(() => bridge.call('phone.networkSettings', {})), [bridge, run]),
  };
}
