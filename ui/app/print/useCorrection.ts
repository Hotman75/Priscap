import { useEffect, useRef, useState } from 'react';
import type { Bridge, WorkDocument } from '../../bridge';
import { type PagesDesk, usePagesDesk } from '../pages/usePagesDesk';
import { type Action, useAction } from '../printers/useAction';
import type { OpenDocument } from './useDocument';
import type { Preview } from './usePreview';

export interface Correction {
  pages: PagesDesk;
  /** The words of the open document are being corrected. */
  isOpen: boolean;
  /** The document is signed: the user has to know what a correction does to it. */
  isAsking: boolean;
  taking: Action;
  /** The corrected pages leave as soon as their preview is there. */
  isPrinting: boolean;
  open(): void;
  /** Goes on although the document is signed. */
  openCopy(): void;
  giveUp(): void;
  /** Back to the settings, with the corrected pages in place of the document. */
  leave(isPrinted: boolean): void;
}

/** What the pages look like: the same after a correction and its undoing. */
const lookOf = ({ pages }: WorkDocument) => pages.map(({ large, corrections }) => `${large} ${corrections}`).join('\n');

/** The words of the document to print, corrected before it is printed. The file itself is left alone. */
export function useCorrection(bridge: Bridge, file: OpenDocument, printerId: string | null, preview: Preview, print: () => void): Correction {
  const pages = usePagesDesk(bridge, 'print');
  const taking = useAction();
  const documentId = file.document?.id ?? null;
  const [openId, setOpenId] = useState<string | null>(null);
  const [askedId, setAskedId] = useState<string | null>(null);
  const [printing, setPrinting] = useState<{ id: string; printerId: string | null } | null>(null);
  /** What the open document looks like: nothing has to be made again while the pages look the same. */
  const shown = useRef<{ id: string; look: string } | null>(null);
  const isPrinting = printing !== null && printing.id === documentId;
  const isReady = preview.isCurrent && !file.opening.isRunning;

  useEffect(() => {
    if (!printing || !isPrinting) return;
    // Another printer, or no preview: the user decides again.
    if (printing.printerId !== printerId || preview.failure) setPrinting(null);
    else if (isReady) {
      setPrinting(null);
      print();
    }
  }, [printing, isPrinting, isReady, printerId, preview.failure, print]);

  const take = () => {
    if (!documentId || taking.isRunning) return;
    setAskedId(null);
    void taking.run(async () => {
      const { document } = await bridge.call('pages.takeDocument', { id: documentId });
      if (document && shown.current?.id !== documentId) shown.current = { id: documentId, look: lookOf(document) };
      setOpenId(documentId);
    });
  };

  const leave = async (isPrinted: boolean) => {
    if (!documentId) return;
    const document = await pages.settled().catch(() => null);
    // A change failed: the pages stay on the screen, with the reason.
    if (!document) return;
    setOpenId(null);
    const look = lookOf(document);
    if (look === shown.current?.look) {
      if (isPrinted) setPrinting({ id: documentId, printerId });
      return;
    }
    file.replace(documentId, async () => {
      const made = await bridge.call('pages.toPrint', { desk: 'print' });
      shown.current = { id: made.id, look };
      if (isPrinted) setPrinting({ id: made.id, printerId });
      return made;
    });
  };

  return {
    pages,
    isOpen: documentId !== null && openId === documentId,
    isAsking: documentId !== null && askedId === documentId,
    taking,
    isPrinting,
    open: () => (file.document?.isSigned ? setAskedId(documentId) : take()),
    openCopy: take,
    giveUp: () => setAskedId(null),
    leave: (isPrinted) => void leave(isPrinted),
  };
}
