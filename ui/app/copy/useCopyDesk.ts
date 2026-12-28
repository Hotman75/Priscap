import { useEffect, useRef, useState } from 'react';
import type { Bridge, InkSavingChoice, PrintAnswer, PrintRun, ScanChoices, ScanRun, WorkPage } from '../../bridge';
import { type PagesDesk, usePagesDesk } from '../pages/usePagesDesk';
import { type Choices, useChoices } from '../print/useChoices';
import { type Action, useAction } from '../printers/useAction';
import { sourceToResume } from '../scan/choices';
import { type ScanDesk, useScanDesk } from '../scan/useScanDesk';

export interface CopyDesk {
  settings: Choices;
  scan: ScanDesk;
  pages: PagesDesk;
  /** The print of this copy, not one from elsewhere. */
  run: PrintRun | null;
  /** What the printer said before starting, for the user to decide. */
  warning: PrintAnswer | null;
  /** The printer or the settings changed on the way: nothing is printed before the user has looked. */
  isHeld: boolean;
  /** These pages have been printed. */
  isPrinted: boolean;
  printing: Action;
  /** Scans one more page, or all the sheets of the feeder. @param showsFirst To look at the pages before they are printed. */
  copy(showsFirst: boolean): void;
  /** Goes on after a problem, from the same place. The user looks at the pages before they are printed: a sheet may be missing. */
  resume(): void;
  print(ignoresWarnings: boolean): void;
  cancel(): void;
  /** Back to the pages. */
  again(): void;
  /** Forgets the pages, for another copy. */
  finish(): void;
}

/** The document made of the pages, and the pages it was made of. */
interface Made {
  documentId: string;
  pages: readonly WorkPage[] | undefined;
}

/** What the user asked for when the scan started. It holds until the scan ends, or the user stops it. */
interface Wish {
  showsFirst: boolean;
  /** The printer and its settings. */
  way: string;
}

/**
 * Paper to paper. A stack in the feeder is printed as soon as it has been read;
 * from the glass, the user says when the last page is in.
 */
export function useCopyDesk(
  bridge: Bridge,
  printerId: string | null,
  scanRuns: readonly ScanRun[],
  printRun: PrintRun | null,
  isOpen: boolean,
  documentName: string,
  inkSaving: InkSavingChoice,
): CopyDesk {
  const [wasOpened, setWasOpened] = useState(isOpen);
  useEffect(() => {
    if (isOpen) setWasOpened(true);
  }, [isOpen]);

  const settings = useChoices(bridge, wasOpened ? printerId : null, null, 0, inkSaving);
  const scan = useScanDesk(bridge, 'copy', printerId, scanRuns, isOpen);
  const pages = usePagesDesk(bridge, 'copy');
  const printing = useAction();
  const [warned, setWarned] = useState<{ way: string; content: Made['pages']; answer: PrintAnswer } | null>(null);
  const [isMine, setMine] = useState(false);
  const made = useRef<Made | null>(null);
  /** The pages of the last print. */
  const sent = useRef<Made['pages']>(undefined);
  const wish = useRef<Wish | null>(null);
  const asking = useRef<AbortController | null>(null);
  const [isHeld, setHeld] = useState(false);
  const [printed, setPrinted] = useState<readonly WorkPage[] | undefined>(undefined);
  const { choices } = settings;
  const content = pages.document?.pages;
  const { forget } = printing;

  useEffect(() => {
    if (!printRun) setMine(false);
  }, [printRun]);

  // By value: the same settings may be told again.
  const way = JSON.stringify([printerId, choices]);
  // An answer holds for these pages with these choices only.
  useEffect(() => forget(), [way, content, forget]);
  useEffect(
    () => () => {
      // What was asked with the other settings must not leave any more.
      if (!asking.current) return;
      asking.current.abort();
      setHeld(true);
    },
    [way],
  );
  const isDone = isMine && printRun?.stage === 'completed';
  useEffect(() => {
    if (isDone) setPrinted(sent.current);
  }, [isDone]);

  const release = async () => {
    const old = made.current;
    made.current = null;
    if (old) await bridge.call('documents.close', { id: old.documentId }).catch(() => {});
  };

  const print = async (ignoresWarnings: boolean) => {
    if (!printerId || !choices || printing.isRunning) return;
    setWarned(null);
    setHeld(false);
    const abort = new AbortController();
    asking.current = abort;
    await printing.run(async () => {
      try {
        // The changes that were waiting count, and a warning was about the pages before them.
        const now = (await pages.settled())?.pages;
        if (abort.signal.aborted) return;
        if (!made.current || made.current.pages !== now) {
          await release();
          const { id } = await bridge.call('pages.toPrint', { desk: 'copy' });
          made.current = { documentId: id, pages: now };
          // Closed meanwhile: nobody would let go of it.
          if (abort.signal.aborted) return await release();
        }
        const { documentId } = made.current;
        const print = { documentId, printerId, choices };
        const answer = await bridge.call('print.start', { print, ignoresWarnings: ignoresWarnings && now === content }, abort.signal);
        if (abort.signal.aborted) {
          // Too late to hold it back: it has left.
          if (answer.isStarted) await bridge.call('print.cancel', {});
          return;
        }
        if (answer.isStarted) {
          sent.current = now;
          setMine(true);
        } else setWarned({ way, content: now, answer });
      } catch (error) {
        if (!abort.signal.aborted) throw error;
      } finally {
        if (asking.current === abort) asking.current = null;
      }
    });
  };

  const latestPrint = useRef(print);
  latestPrint.current = print;
  const { run } = scan;
  const runId = run?.id;
  const stage = run?.stage;
  const source = run?.source;
  const latestWay = useRef(way);
  latestWay.current = way;
  useEffect(() => {
    if (stage === undefined || stage === 'scanning' || stage === 'stopping') return;
    const wanted = wish.current;
    wish.current = null;
    // Never after a stop or a problem: the copy would be short of pages.
    // From the glass, there may be another page to come.
    if (stage !== 'done' || !wanted || wanted.showsFirst || source === 'glass') return;
    if (wanted.way === latestWay.current) void latestPrint.current(false);
    else setHeld(true);
  }, [runId, stage, source]);

  const start = async (from: ScanChoices['source'], showsFirst: boolean) => {
    setHeld(false);
    const asked = { showsFirst, way };
    wish.current = asked;
    const isStarted = await scan.start(documentName, {
      source: from,
      content: 'document',
      color: choices?.color === 'color' ? 'color' : 'gray',
      resolution: 300,
      size: 'automatic',
    });
    if (!isStarted && wish.current === asked) wish.current = null;
  };

  const stop = () => {
    // At once: the last page may be in before the scanner hears of it.
    wish.current = null;
    scan.stop();
  };

  return {
    settings,
    scan: { ...scan, stop },
    pages,
    run: isMine ? printRun : null,
    warning: warned?.way === way && warned.content === content ? warned.answer : null,
    isHeld,
    isPrinted: content !== undefined && printed === content,
    printing,
    // The core looks into the feeder when the scan starts: what is known here may be a moment old.
    copy: (showsFirst) => void start(null, showsFirst),
    resume: () => run && void start(sourceToResume(run, printerId), true),
    print: (ignoresWarnings) => void print(ignoresWarnings),
    cancel: () => void bridge.call('print.cancel', {}).catch(() => {}),
    again: () => void bridge.call('print.dismiss', {}).catch(() => {}),
    finish: () => {
      wish.current = null;
      asking.current?.abort();
      asking.current = null;
      setHeld(false);
      settings.resetInk();
      if (isMine) void bridge.call('print.dismiss', {}).catch(() => {});
      scan.dismiss();
      void release().then(() => pages.close());
    },
  };
}
