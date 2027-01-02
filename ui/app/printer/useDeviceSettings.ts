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
  /** What was read before a later change, or a later reading, no longer counts. */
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

  const correct = useCallback(
    (kind: PrinterSetting['kind'], value: Partial<PrinterSetting>) => {
      refreshing.current?.abort();
      setSettings((shown) => shown && { ...shown, items: shown.items.map((item) => (item.kind === kind ? { ...item, ...value } : item)) });
    },
    [],
  );

  const refresh = useCallback(() => {
    refreshing.current?.abort();
    const asked = new AbortController();
    refreshing.current = asked;
    bridge.call('printers.settings', { id: printerId }, asked.signal).then(
      // Cut short, it would take away settings that are on the screen.
      (read) => !asked.signal.aborted && read.isComplete && setSettings(read),
      () => undefined,
    );
  }, [bridge, printerId]);

  return { settings, failure, readAgain, correct, refresh };
}
