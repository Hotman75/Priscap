import { useState } from 'react';
import type { Bridge, PrintAnswer, PrintRun } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { usePrintRun } from '../print/usePrintRun';
import { type Action, useAction } from '../printers/useAction';

export interface TestPage {
  /** The test page under way, or the last one until it is put away. Found again when the screen is opened again. */
  run: PrintRun | null;
  /** What the printer said instead of starting. */
  answer: PrintAnswer | null;
  printing: Action;
  print(ignoresWarnings: boolean): void;
  cancel(): void;
  dismiss(): void;
}

/** Prints the test page of one printer. */
export function useTestPage(bridge: Bridge, id: string, t: Translate): TestPage {
  const last = usePrintRun(bridge);
  const [answer, setAnswer] = useState<PrintAnswer | null>(null);
  const printing = useAction();
  const name = t('testPage.name');

  return {
    run: last?.printerId === id && last.documentName === name ? last : null,
    answer,
    printing,
    print: (ignoresWarnings) => {
      if (printing.isRunning) return;
      setAnswer(null);
      void printing.run(async () => {
        const given = await bridge.call('upkeep.testPage', { id, name, letters: t('testPage.letters'), ignoresWarnings });
        setAnswer(given.isStarted ? null : given);
      });
    },
    cancel: () => void printing.run(() => bridge.call('print.cancel', {})),
    dismiss: () => void printing.run(() => bridge.call('print.dismiss', {})),
  };
}
