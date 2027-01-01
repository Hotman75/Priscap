import { useCallback, useEffect, useState } from 'react';
import type { BridgeError, PrinterSettingList } from '../../bridge';
import { usePrinters } from '../printers/printers';
import { failureOf } from '../printers/useAction';

export interface DeviceSettings {
  /** Null while the printer is being asked. */
  settings: PrinterSettingList | null;
  failure: BridgeError | null;
  readAgain(): void;
}

/** How the printer itself is set. It is asked once: each reading may wake it up. */
export function useDeviceSettings(printerId: string): DeviceSettings {
  const { bridge } = usePrinters();
  const [settings, setSettings] = useState<PrinterSettingList | null>(null);
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [turn, setTurn] = useState(0);

  useEffect(() => {
    const asked = new AbortController();
    bridge.call('printers.settings', { id: printerId }, asked.signal).then(
      (read) => !asked.signal.aborted && setSettings(read),
      (error: unknown) => !asked.signal.aborted && setFailure(failureOf(error)),
    );
    return () => asked.abort();
  }, [bridge, printerId, turn]);

  const readAgain = useCallback(() => {
    setSettings(null);
    setFailure(null);
    setTurn((last) => last + 1);
  }, []);

  return { settings, failure, readAgain };
}
