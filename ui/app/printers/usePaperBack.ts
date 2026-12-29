import { useEffect, useRef, useState } from 'react';
import type { PrinterCard } from '../../bridge';
import { usePrinters } from './printers';
import { useAction, type Action } from './useAction';
import { blockingCause } from './wording';

export interface PaperBack {
  /** The printer waits for paper: the user can say that there is some again. */
  isAwaited: boolean;
  checking: Action;
  /** The user added paper, and the printer still finds none. */
  isStillMissing: boolean;
  /** The user added paper, and the printer works again. */
  isGoingAgain: boolean;
  tell(): Promise<void>;
  dismiss(): void;
}

/** Some printers take a moment to notice the paper, and the first answer can be a look that had begun before. */
const secondLookDelay = 2500;

const awaitsPaper = (printer: PrinterCard | undefined) => printer !== undefined && blockingCause(printer.health)?.kind === 'paperEmpty';

/**
 * The user added paper: asks the printer whether it sees it. Nothing is sent to change anything.
 * @param isWatched Whether the paper still matters here. What was said is forgotten when it no longer does.
 */
export function usePaperBack(printer: PrinterCard | undefined, isWatched = true): PaperBack {
  const { bridge } = usePrinters();
  const checking = useAction();
  const [told, setTold] = useState<{ id: string; isSeen: boolean } | null>(null);
  const latest = useRef(printer);
  useEffect(() => {
    latest.current = printer;
  }, [printer]);

  const health = printer?.health;
  const isAwaited = awaitsPaper(printer);
  const isTold = told !== null && told.id === printer?.id;

  if (isTold && health) {
    const isStopped = blockingCause(health) !== undefined;
    // Nothing left to print, or a stop that is another story.
    if (!isWatched || health.state === 'ready' || (isStopped && (told.isSeen || !isAwaited))) setTold(null);
    else if (!told.isSeen && health.state === 'busy' && !isStopped) setTold({ ...told, isSeen: true });
  }
  // It goes on after all: a look that failed no longer matters.
  if (checking.failure && !(isAwaited && isWatched)) checking.forget();

  return {
    isAwaited,
    checking,
    isStillMissing: isTold && !told.isSeen && isAwaited && !checking.isRunning,
    isGoingAgain: isTold && told.isSeen && health?.state === 'busy',
    tell: async () => {
      if (!printer) return;
      const { id } = printer;
      const look = () => bridge.call('printers.refresh', { id });
      setTold({ id, isSeen: false });
      const isAnswered = await checking.run(async () => {
        await look();
        await new Promise((resolve) => setTimeout(resolve, secondLookDelay));
        if (latest.current?.id === id && awaitsPaper(latest.current)) await look();
      });
      if (!isAnswered) setTold(null);
    },
    dismiss: () => setTold(null),
  };
}
