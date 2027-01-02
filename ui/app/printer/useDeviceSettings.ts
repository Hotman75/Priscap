import { useCallback, useEffect, useRef, useState } from 'react';
import type { BridgeError, PrinterSetting, PrinterSettingList } from '../../bridge';
import { usePrinters } from '../printers/printers';
import { failureOf } from '../printers/useAction';

export interface DeviceSettings {
  /** Null while the printer is being asked. */
  settings: PrinterSettingList | null;
  failure: BridgeError | null;
  readAgain(): void;
  /** Shows another value of a setting, without asking the printer. */
  correct(kind: PrinterSetting['kind'], value: Partial<PrinterSetting>): void;
  /** Asks again, and keeps what is shown meanwhile, or if the printer does not answer to the end. */
  refresh(): void;
}

/** How the printer itself is set. It is asked once: each reading may wake it up. */
export function useDeviceSettings(printerId: string): DeviceSettings {
  const { bridge } = usePrinters();
  const [settings, setSettings] = useState<PrinterSettingList | null>(null);
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [turn, setTurn] = useState(0);
  /** The reading on its way: what it brings no longer counts after a later change, or a later reading. */
  const refreshing = useRef<AbortController>(undefined);

  useEffect(() => {
    const asked = new AbortController();
    bridge.call('printers.settings', { id: printerId }, asked.signal).then(
      (read) => !asked.signal.aborted && setSettings(read),
      (error: unknown) => !asked.signal.aborted && setFailure(failureOf(error)),
    );
    return () => {
      asked.abort();
      refreshing.current?.abort();
    };
  }, [bridge, printerId, turn]);

  const readAgain = useCallback(() => {
    setSettings(null);
    setFailure(null);
    setTurn((last) => last + 1);
  }, []);

  const refresh = useCallback(() => {
    refreshing.current?.abort();
    const asked = new AbortController();
    refreshing.current = asked;
    const isOver = () => {
      if (refreshing.current === asked) refreshing.current = undefined;
    };
    bridge.call('printers.settings', { id: printerId }, asked.signal).then((read) => {
      // Cut short, it would take away settings that are on the screen.
      if (!asked.signal.aborted && read.isComplete) setSettings(read);
      isOver();
    }, isOver);
  }, [bridge, printerId]);

  const correct = useCallback(
    (kind: PrinterSetting['kind'], value: Partial<PrinterSetting>) => {
      setSettings((shown) => shown && { ...shown, items: shown.items.map((item) => (item.kind === kind ? { ...item, ...value } : item)) });
      // What is being read may be from before this change, yet still tells of the other settings: asked again.
      if (refreshing.current) refresh();
    },
    [refresh],
  );

  return { settings, failure, readAgain, correct, refresh };
}
