import { useCallback, useEffect, useRef, useState } from 'react';
import type { Bridge, DevicePageState } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

export interface DevicePage {
  /** Null until the core has told it. */
  state: DevicePageState | null;
  /** The last thing asked, when it failed. */
  action: Action;
  /** Where the page goes, in the interface. */
  place: React.RefObject<HTMLDivElement | null>;
  reopen(): void;
  trust(): void;
}

/** Shows the page of a printer for as long as the screen that uses it is there. */
export function useDevicePage(bridge: Bridge, printerId: string): DevicePage {
  const [state, setState] = useState<DevicePageState | null>(null);
  const action = useAction();
  const { run } = action;
  const visit = useRef('');
  /** How many times the core told the state by itself. */
  const told = useRef(0);
  const place = useRef<HTMLDivElement>(null);

  const open = useCallback(
    () =>
      void run(async () => {
        const id = visit.current;
        const before = told.current;
        const opened = await bridge.call('devicePage.open', { visit: id, printerId });
        // What was announced meanwhile is newer.
        if (visit.current === id && told.current === before) setState(opened);
      }),
    [bridge, printerId, run],
  );

  useEffect(() => {
    const id = crypto.randomUUID();
    visit.current = id;
    const stop = bridge.on('devicePage.changed', (next) => {
      if (next.visit !== id) return;
      told.current += 1;
      setState(next);
    });
    open();
    const unfollow = follow(place.current, (spot) => {
      // The app may be closing.
      void bridge.call('devicePage.place', { visit: id, ...spot }).catch(() => {});
    });
    return () => {
      visit.current = '';
      stop();
      unfollow();
      void bridge.call('devicePage.close', { visit: id }).catch(() => {});
    };
  }, [bridge, open]);

  const certificate = state?.certificate ?? null;
  return {
    state,
    action,
    place,
    reopen: open,
    trust: useCallback(() => {
      if (certificate === null) return;
      void run(() => bridge.call('devicePage.trust', { visit: visit.current, certificate }));
    }, [bridge, run, certificate]),
  };
}

interface Spot {
  left: number;
  top: number;
  width: number;
  height: number;
  scale: number;
  isCovered: boolean;
}

/** The page lies over the interface: it has to move with its place, and to leave when a dialog or a menu comes over it. */
function follow(element: HTMLElement | null, tell: (spot: Spot) => void): () => void {
  if (!element) return () => {};
  let last = '';
  const look = () => {
    const all = element.getBoundingClientRect();
    // The page would lie over the bars around the part that scrolls, and over its own address.
    const seen = element.closest('main')?.getBoundingClientRect() ?? all;
    const left = Math.max(all.left, seen.left);
    const head = element.parentElement?.querySelector('header')?.getBoundingClientRect();
    const top = Math.max(all.top, seen.top, head?.bottom ?? 0);
    const spot = {
      left,
      top,
      width: Math.max(0, Math.min(all.right, seen.right) - left),
      height: Math.max(0, Math.min(all.bottom, seen.bottom) - top),
      scale: window.devicePixelRatio,
      isCovered: element.closest('[inert], [aria-hidden="true"]') !== null || document.querySelector(':popover-open') !== null,
    };
    const written = JSON.stringify(spot);
    if (written === last) return;
    last = written;
    tell(spot);
  };
  const sizes = new ResizeObserver(look);
  sizes.observe(element);
  const layers = new MutationObserver(look);
  layers.observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['aria-hidden', 'inert'] });
  window.addEventListener('resize', look);
  document.addEventListener('scroll', look, true);
  document.addEventListener('toggle', look, true);
  look();
  return () => {
    sizes.disconnect();
    layers.disconnect();
    window.removeEventListener('resize', look);
    document.removeEventListener('scroll', look, true);
    document.removeEventListener('toggle', look, true);
  };
}
