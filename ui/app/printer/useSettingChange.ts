import { useCallback, useState } from 'react';
import type { BridgeError, KeySoundChange, KeySoundLevel, ScreenLanguageChange, SettingChange as SleepChange } from '../../bridge';
import { usePrinters, type Printers } from '../printers/printers';
import { useAction } from '../printers/useAction';

/** A setting of the printer, and the value wanted for it. */
export type Wanted = { kind: 'sleep'; to: number } | { kind: 'keySound'; to: KeySoundLevel } | { kind: 'screenLanguage'; to: string };

/** What came of a change, once the printer was read again. */
export type Came = ({ kind: 'sleep' } & SleepChange) | ({ kind: 'keySound' } & KeySoundChange) | ({ kind: 'screenLanguage' } & ScreenLanguageChange);

export interface SettingChanging {
  /** Null before the first one; nothing came yet of one that is on its way. */
  last: { wanted: Wanted; came: Came | null } | null;
  isRunning: boolean;
  /** Nothing was sent. */
  failure: BridgeError | null;
  change(wanted: Wanted): void;
  /** What came of it is no longer worth showing. */
  forget(): void;
}

async function send(bridge: Printers['bridge'], id: string, { kind, to }: Wanted): Promise<Came> {
  switch (kind) {
    case 'sleep':
      return { kind, ...(await bridge.call('printers.setSleep', { id, minutes: to })) };
    case 'keySound':
      return { kind, ...(await bridge.call('printers.setKeySound', { id, level: to })) };
    case 'screenLanguage':
      return { kind, ...(await bridge.call('printers.setScreenLanguage', { id, language: to })) };
  }
}

/** Changes the settings of the printer, one at a time. @param onDone told of what came of it, once the printer was read again. */
export function useSettingChange(id: string, onDone: (came: Came) => void): SettingChanging {
  const { bridge } = usePrinters();
  const { isRunning, failure, run } = useAction();
  const [last, setLast] = useState<SettingChanging['last']>(null);

  const change = useCallback(
    (wanted: Wanted) => {
      setLast({ wanted, came: null });
      void run(async () => {
        const came = await send(bridge, id, wanted);
        setLast({ wanted, came });
        onDone(came);
      });
    },
    [bridge, id, run, onDone],
  );

  const forget = useCallback(() => setLast(null), []);

  return { last, isRunning, failure, change, forget };
}
