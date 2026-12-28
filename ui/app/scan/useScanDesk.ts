import { useEffect, useState } from 'react';
import type { Bridge, FeederContent, PageDesk, ScanChoices, ScanRun } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';
import { useFeeder } from './useFeeder';
import { type ScanSettings, useScanChoices } from './useScanChoices';
import { isScanning } from './useScanRun';

export interface ScanDesk {
  settings: ScanSettings;
  feeder: FeederContent;
  /** The scan for this desk, or its last one until it is put away. */
  run: ScanRun | null;
  /** The scanner works for the other desk. */
  isScannerTaken: boolean;
  starting: Action;
  /** The pages join those of the desk. @returns whether it started. */
  start(documentName: string, part?: Partial<ScanChoices>): Promise<boolean>;
  stop(): void;
  /** Puts the last scan away. Its pages stay. */
  dismiss(): void;
}

/** Everything about scanning for one desk. Lives above the screens: a scan goes on while the user looks elsewhere. */
export function useScanDesk(bridge: Bridge, desk: PageDesk, printerId: string | null, runs: readonly ScanRun[], isOpen: boolean): ScanDesk {
  // Nothing is asked of the scanner before the first visit.
  const [wasOpened, setWasOpened] = useState(isOpen);
  useEffect(() => {
    if (isOpen) setWasOpened(true);
  }, [isOpen]);

  const settings = useScanChoices(bridge, wasOpened ? printerId : null);
  const active = runs.find(isScanning);
  const isBusy = active !== undefined;
  const feeder = useFeeder(bridge, isOpen && !isBusy && settings.offer ? printerId : null);
  const starting = useAction();
  const { choices } = settings;

  return {
    settings,
    feeder,
    run: runs.find((each) => each.desk === desk) ?? null,
    isScannerTaken: active !== undefined && active.desk !== desk,
    starting,
    start: async (documentName, part) => {
      if (!printerId || !choices || isBusy || starting.isRunning) return false;
      return starting.run(() => bridge.call('scan.start', { desk, printerId, choices: { ...choices, ...part }, documentName }));
    },
    stop: () => void bridge.call('scan.stop', {}).catch(() => {}),
    dismiss: () => void bridge.call('scan.dismiss', { desk }).catch(() => {}),
  };
}
