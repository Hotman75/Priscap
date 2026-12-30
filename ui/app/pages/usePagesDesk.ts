import { useCallback, useEffect, useRef, useState } from 'react';
import type { Bridge, Commands, PageDesk, WordChange, WordChanged, WorkDocument } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

type PageCommand = 'pages.turn' | 'pages.crop' | 'pages.delete' | 'pages.move' | 'pages.undo' | 'pages.redo';

export type EditPages = <N extends PageCommand>(command: N, request: Omit<Commands[N]['request'], 'desk'>) => void;

export interface PagesDesk {
  kind: PageDesk;
  document: WorkDocument | null;
  editing: Action;
  edit: EditPages;
  /** Writes a word again. @returns how it went, or null after a failure, which `editing` tells. */
  correct(change: Omit<WordChange, 'desk'>): Promise<WordChanged | null>;
  /** Waits for the changes already asked for. Fails when one of them did. @returns the pages as they are then. */
  settled(): Promise<WorkDocument | null>;
  /** The pages that the user looked at and found whole, whatever the app thinks of them. Those of this document only. */
  wholeIds: readonly number[];
  keepWhole(page: number): void;
  /** The page being looked at, the same from one view to another. Null for the first one. */
  chosenId: number | null;
  choose(page: number | null): void;
  /** Gives up the pages. @returns whether it worked. */
  close(): Promise<boolean>;
}

/** The scanned pages of one desk, as the core keeps them. */
export function usePagesDesk(bridge: Bridge, desk: PageDesk): PagesDesk {
  const [document, setDocument] = useState<WorkDocument | null>(null);
  const [whole, setWhole] = useState<{ document: WorkDocument['id']; pages: readonly number[] } | null>(null);
  const [chosen, setChosen] = useState<{ document: WorkDocument['id']; page: number | null } | null>(null);
  const editing = useAction();
  const { run } = editing;
  const last = useRef<Promise<unknown>>(Promise.resolve());
  const waiting = useRef(0);
  /** What went wrong since there was last nothing to wait for. */
  const trouble = useRef<{ error: unknown } | null>(null);
  /** The same as the state, for those who cannot wait for the next drawing of the screen. */
  const latest = useRef<WorkDocument | null>(null);

  useEffect(() => {
    let isTold = false;
    const take = (next: WorkDocument | null) => {
      latest.current = next;
      setDocument(next);
    };
    const stop = bridge.on('pages.changed', (state) => {
      if (state.desk !== desk) return;
      isTold = true;
      take(state.document);
    });
    // Pages may be there already after a reload. What was told since is newer.
    bridge.call('pages.read', { desk }).then(
      (state) => {
        if (!isTold) take(state.document);
      },
      () => {},
    );
    return () => {
      isTold = true;
      stop();
    };
  }, [bridge, desk]);

  // In the order of the clicks: each one waits for the one before.
  const inTurn = useCallback(
    (work: () => Promise<unknown>): Promise<boolean> => {
      if (waiting.current === 0) trouble.current = null;
      waiting.current++;
      const noted = async () => {
        try {
          await work();
        } catch (error) {
          trouble.current ??= { error };
          throw error;
        }
      };
      const next = last.current.then(() => run(noted)).finally(() => waiting.current--);
      last.current = next;
      return next;
    },
    [run],
  );

  const edit = useCallback<EditPages>(
    (command, request) => void inTurn(() => bridge.call(command, { ...request, desk } as Commands[typeof command]['request'])),
    [bridge, desk, inTurn],
  );
  const correct = useCallback(
    async (change: Omit<WordChange, 'desk'>) => {
      let changed: WordChanged | null = null;
      await inTurn(async () => {
        changed = await bridge.call('pages.correct', { ...change, desk });
      });
      return changed;
    },
    [bridge, desk, inTurn],
  );
  const close = useCallback(() => inTurn(() => bridge.call('pages.close', { desk })), [bridge, desk, inTurn]);

  const settled = useCallback(async () => {
    // A failure from before was shown: whoever asks now has seen it.
    if (waiting.current === 0) return latest.current;
    let seen: Promise<unknown>;
    do {
      seen = last.current;
      await seen;
    } while (seen !== last.current);
    if (trouble.current) throw trouble.current.error;
    return latest.current;
  }, []);

  const wholeIds = whole && whole.document === document?.id ? whole.pages : [];
  const keepWhole = (page: number) => {
    if (document) setWhole({ document: document.id, pages: [...wholeIds, page] });
  };

  const documentId = document?.id;
  const choose = useCallback((page: number | null) => documentId !== undefined && setChosen({ document: documentId, page }), [documentId]);
  const chosenId = chosen && chosen.document === documentId ? chosen.page : null;

  return { kind: desk, document, editing, edit, correct, settled, wholeIds, keepWhole, chosenId, choose, close };
}
