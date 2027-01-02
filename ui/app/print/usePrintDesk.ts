import { useEffect, useMemo, useRef, useState } from 'react';
import type { Bridge, InkSavingChoice, PrintAnswer, PrintRequest, PrintRun, TakenFiles } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';
import { keepsAllInk } from './choices';
import { type Correction, useCorrection } from './useCorrection';
import { type Choices, useChoices } from './useChoices';
import { mostTogether, type OpenDocument, useDocument } from './useDocument';
import { type InkGain, useInkGain } from './useInkGain';
import { type Preview, usePreview } from './usePreview';
import { isOver, usePrintRun } from './usePrintRun';
import { type Unprinted, useUnprinted } from './useUnprinted';

export interface PrintDesk {
  file: OpenDocument;
  settings: Choices;
  preview: Preview;
  /** The one in sight, counted from 0. */
  sheet: number;
  showSheet(place: number): void;
  /** On the sheet in sight, with the ink saving chosen. */
  inkGain: InkGain;
  /** What the printer said before starting, for the user to decide. */
  warning: PrintAnswer | null;
  starting: Action;
  correction: Correction;
  unprinted: Unprinted;
  run: PrintRun | null;
  /** Whether the open document is the one of the print: another may have been opened since. */
  isPrinted: boolean;
  /** Files join the documents already gathered; otherwise they take the place of what is open. */
  drop(files: readonly File[]): void;
  /** Like {@link drop}. @param ask Hands over what the phone sent, once nothing can be lost by it. Only so many: there is no room for more. */
  receive(ask: (most: number) => Promise<TakenFiles>): void;
  start(ignoresWarnings: boolean): void;
  cancel(): void;
  /** Puts the last print away. */
  dismiss(): void;
}

/** Everything about printing. Lives above the screens: a document stays open while the user looks elsewhere. */
export function usePrintDesk(bridge: Bridge, printerId: string | null, inkSaving: InkSavingChoice): PrintDesk {
  const file = useDocument(bridge);
  const documentId = file.document?.id ?? null;
  const settings = useChoices(bridge, documentId && printerId, file.origin, file.batch, inkSaving);
  const run = usePrintRun(bridge);
  const starting = useAction();
  const [warned, setWarned] = useState<{ request: PrintRequest; answer: PrintAnswer } | null>(null);
  /** @property runId Unknown until the print is told. @property after The print that was there before it. */
  const [printed, setPrinted] = useState<{ documentId: string; after: string | null; runId: string | null } | null>(null);
  const asking = useRef<AbortController | null>(null);
  const { choices } = settings;
  const { forget } = starting;

  const request = useMemo(
    () => (documentId && printerId && choices ? { documentId, printerId, choices } : null),
    [documentId, printerId, choices],
  );
  const preview = usePreview(bridge, request);
  const [chosen, setChosen] = useState<{ documentId: string | null; place: number }>({ documentId: null, place: 0 });
  // Another document starts at its first sheet; fewer sheets show the last one.
  const sheet = Math.min(chosen.documentId === documentId ? chosen.place : 0, Math.max((preview.preview?.sheets.length ?? 1) - 1, 0));
  // A print takes the place of the settings on the screen: nothing is measured meanwhile.
  const savesInk = run === null && !preview.failure && choices !== null && choices.inkSaving !== 'none' && !keepsAllInk(choices.paperType);
  const inkGain = useInkGain(bridge, savesInk ? request : null, sheet, preview.isCurrent);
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

  // Another screen can print too: that print says nothing of the document that is open here.
  useEffect(() => {
    if (run) setPrinted((known) => (known && known.runId === null && run.id !== known.after ? { ...known, runId: run.id } : known));
  }, [run, printed]);

  const start = async (ignoresWarnings: boolean) => {
    if (!request || !preview.isCurrent || starting.isRunning || file.opening.isRunning) return;
    setWarned(null);
    setPrinted({ documentId: request.documentId, after: run?.id ?? null, runId: null });
    const abort = new AbortController();
    asking.current = abort;
    await starting.run(async () => {
      try {
        const answer = await bridge.call('print.start', { print: request, ignoresWarnings }, abort.signal);
        if (answer.isStarted) {
          unprinted.noteSent();
          return;
        }
        setPrinted(null);
        if (!abort.signal.aborted) setWarned({ request, answer });
      } catch (error) {
        setPrinted(null);
        if (!abort.signal.aborted) throw error;
      }
    });
  };

  const correction = useCorrection(bridge, file, printerId, preview, () => void start(false));
  const unprinted = useUnprinted(correction, run);
  const isGathering = file.parts.length > 1 && run === null;

  return {
    file: {
      ...file,
      choose: () => unprinted.before(file.choose),
      take: (ask) => unprinted.before(() => file.take(ask)),
      remove: (id) => unprinted.before(() => file.remove(id), id),
      close: () => (file.locked ? file.close() : unprinted.before(file.close)),
    },
    settings,
    preview,
    sheet,
    showSheet: (place) => setChosen({ documentId, place }),
    inkGain,
    warning: warned?.request === request ? (warned?.answer ?? null) : null,
    starting,
    correction,
    unprinted,
    run,
    isPrinted: documentId !== null && documentId === printed?.documentId && (printed.runId === null || printed.runId === run?.id),
    drop: (files) => (isGathering ? file.drop(files, true) : unprinted.before(() => file.drop(files, false))),
    receive: (ask) => {
      const bring = async () => {
        const { files, left } = await ask(mostTogether - (isGathering ? file.parts.length : 0));
        if (files.length > 0 || left > 0) file.receive(files, isGathering, left > 0);
      };
      // It only fails when the app is closing.
      const act = () => void bring().catch(() => {});
      if (isGathering) act();
      else unprinted.before(act);
    },
    start: (ignoresWarnings) => void start(ignoresWarnings),
    cancel: () => void bridge.call('print.cancel', {}).catch(() => {}),
    dismiss: () => void bridge.call('print.dismiss', {}).catch(() => {}),
  };
}
