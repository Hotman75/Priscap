import { useEffect, useState } from 'react';
import type { PrinterHealth, SentAction } from '../../bridge';
import { usePrinters } from '../printers/printers';

/**
 * What was sent to the printer, read again each time its state changes: what came of it is known then.
 * @param isSending What comes of it is written down just after the state changed.
 */
export function useSent(printerId: string, health: PrinterHealth, isSending = false): readonly SentAction[] {
  const { bridge } = usePrinters();
  const [actions, setActions] = useState<readonly SentAction[]>([]);

  useEffect(() => {
    let isShown = true;
    bridge.call('printers.sent', { id: printerId }).then(
      (read) => isShown && setActions(read.actions),
      // The printer was removed, or the app is closing.
      () => {},
    );
    return () => void (isShown = false);
  }, [bridge, printerId, health, isSending]);

  return actions;
}
