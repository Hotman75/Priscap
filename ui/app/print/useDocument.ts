import { useCallback, useEffect, useRef, useState } from 'react';
import type { Bridge, DocumentChoice, OpenedDocument } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

export interface LockedDocument {
  id: string;
  name: string;
}

export interface OpenDocument {
  document: OpenedDocument | null;
  /** Waits for its password. */
  locked: LockedDocument | null;
  /** Several files were dropped, and only the first one was taken. */
  isOnlyFirst: boolean;
  opening: Action;
  choose(): void;
  drop(files: readonly File[]): void;
  /** Takes a document that the core has just made. */
  take(ask: () => Promise<OpenedDocument>): void;
  unlock(password: string): void;
  close(): void;
}

/** The document to print: one at a time. */
export function useDocument(bridge: Bridge): OpenDocument {
  const [document, setDocument] = useState<OpenedDocument | null>(null);
  const [locked, setLocked] = useState<LockedDocument | null>(null);
  const [isOnlyFirst, setOnlyFirst] = useState(false);
  const opening = useAction();
  const { run, forget } = opening;
  const openId = useRef<string | null>(null);
  const isBusy = useRef(false);

  const replace = useCallback(
    (next: OpenedDocument | null) => {
      if (openId.current) bridge.call('documents.close', { id: openId.current }).catch(() => {});
      openId.current = next?.id ?? null;
      setDocument(next);
      setLocked(null);
    },
    [bridge],
  );

  const open = useCallback(
    async (ask: () => Promise<DocumentChoice>, isOneOfMany = false) => {
      if (isBusy.current) return;
      isBusy.current = true;
      await run(async () => {
        const { status, document: opened, lockedId, name } = await ask();
        if (status === 'opened') replace(opened);
        else if (status === 'locked') setLocked({ id: lockedId!, name });
        else return;
        setOnlyFirst(isOneOfMany);
      });
      isBusy.current = false;
    },
    [run, replace],
  );

  const lockedId = locked?.id;
  // The core forgets which document waits for a password as soon as another one is opened there.
  useEffect(() => forget(), [lockedId, forget]);

  return {
    document,
    locked,
    isOnlyFirst,
    opening,
    choose: () => void open(() => bridge.call('documents.choose', {})),
    drop: (files) => void open(() => bridge.call('documents.openDropped', { token: bridge.handOver(files) }), files.length > 1),
    take: (ask) =>
      void open(async () => {
        const made = await ask();
        return { status: 'opened', document: made, lockedId: null, name: made.name };
      }),
    unlock: (password) => void (lockedId && open(() => bridge.call('documents.unlock', { lockedId, password }), isOnlyFirst)),
    close: () => {
      forget();
      if (locked) setLocked(null);
      else replace(null);
    },
  };
}
