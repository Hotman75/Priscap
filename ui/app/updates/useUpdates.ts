import { useEffect, useMemo, useState } from 'react';
import type { Bridge, UpdateState } from '../../bridge';

export interface Updates {
  /** Null until the core has told it. */
  state: UpdateState | null;
  check(): void;
  /** Not today. The settings still offer it. */
  postpone(): void;
  install(): void;
  cancel(): void;
  /** How it ended was read. */
  dismiss(): void;
}

type Order = 'updates.check' | 'updates.postpone' | 'updates.install' | 'updates.cancel' | 'updates.dismiss';

/** Follows the updates of the app. What comes of an order is told by the state that follows. */
export function useUpdates(bridge: Bridge): Updates {
  const [state, setState] = useState<UpdateState | null>(null);

  useEffect(() => {
    let isRead = false;
    const stop = bridge.on('updates.changed', (next) => {
      isRead = true;
      setState(next);
    });
    bridge.call('updates.read', {}).then(
      // What was announced meanwhile is newer.
      (read) => isRead || setState(read),
      // The app is closing.
      () => {},
    );
    return () => {
      isRead = true;
      stop();
    };
  }, [bridge]);

  return useMemo(() => {
    const order = (name: Order) => () => void bridge.call(name, {}).catch(() => {});
    return {
      state,
      check: order('updates.check'),
      postpone: order('updates.postpone'),
      install: order('updates.install'),
      cancel: order('updates.cancel'),
      dismiss: order('updates.dismiss'),
    };
  }, [bridge, state]);
}
