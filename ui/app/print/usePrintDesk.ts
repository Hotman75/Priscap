import { useEffect, useMemo, useRef, useState } from 'react';
import type { Bridge, InkSavingChoice, PrintAnswer, PrintRequest, PrintRun } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';
import { type Choices, useChoices } from './useChoices';
import { type OpenDocument, useDocument } from './useDocument';
import { type Preview, usePreview } from './usePreview';
import { isOver, usePrintRun } from './usePrintRun';

export interface PrintDesk {
  file: OpenDocument;
  settings: Choices;
  preview: Preview;
  /** What the printer said before starting, for the user to decide. */
  warning: PrintAnswer | null;
  starting: Action;
  run: PrintRun | null;
  /** Whether the open document is the one of the print: another may have been opened since. */
  isPrinted: boolean;
  /** Files join the documents already gathered; otherwise they take the place of what is open. */
  drop(files: readonly File[]): void;
  start(ignoresWarnings: boolean): void;
  cancel(): void;
  /** Puts the last print away. */
  dismiss(): void;
}

/** Everything about printing. Lives above the screens: a document stays open while the user looks elsewhere. */
export function usePrintDesk(bridge: Bridge, printerId: string | null, inkSaving: InkSavingChoice): PrintDesk {
  const file = useDocument(bridge);
  const documentId = file.document?.id ?? null;
  const settings = useChoices(bridge, documentId && printerId, documentId, file.batch, inkSaving);
  const run = usePrintRun(bridge);
  const starting = useAction();
  const [warned, setWarned] = useState<{ request: PrintRequest; answer: PrintAnswer } | null>(null);
  const [printedId, setPrintedId] = useState<string | null>(null);
  const asking = useRef<AbortController | null>(null);
  const { choices } = settings;
  const { forget } = starting;

  const request = useMemo(
    () => (documentId && printerId && choices ? { documentId, printerId, choices } : null),
    [documentId, printerId, choices],
  );
  const preview = usePreview(bridge, request);
  // What went wrong with other choices says nothing of these, and what was asked with them must not leave any more.
  useEffect(() => {
    forget();
    return () => asking.current?.abort();
  }, [request, forget]);

  // Another document takes the place of a print that has ended.
  const latestRun = useRef(run);
  latestRun.current = run;
  const lockedId = file.locked?.id;
  useEffect(() => {
    if ((documentId || lockedId) && latestRun.current && isOver(latestRun.current)) bridge.call('print.dismiss', {}).catch(() => {});
  }, [bridge, documentId, lockedId]);

  const start = async (ignoresWarnings: boolean) => {
    if (!request || !preview.isCurrent || starting.isRunning || file.opening.isRunning) return;
    setWarned(null);
    setPrintedId(request.documentId);
    const abort = new AbortController();
    asking.current = abort;
    await starting.run(async () => {
      try {
        const answer = await bridge.call('print.start', { print: request, ignoresWarnings }, abort.signal);
        if (!answer.isStarted && !abort.signal.aborted) setWarned({ request, answer });
      } catch (error) {
        if (!abort.signal.aborted) throw error;
      }
    });
  };

  return {
    file,
    settings,
    preview,
    warning: warned?.request === request ? (warned?.answer ?? null) : null,
    starting,
    run,
    isPrinted: documentId !== null && documentId === printedId,
    drop: (files) => file.drop(files, file.parts.length > 1 && run === null),
    start: (ignoresWarnings) => void start(ignoresWarnings),
    cancel: () => void bridge.call('print.cancel', {}).catch(() => {}),
    dismiss: () => void bridge.call('print.dismiss', {}).catch(() => {}),
  };
}
