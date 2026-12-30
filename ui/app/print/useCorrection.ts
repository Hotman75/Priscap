import { useEffect, useRef, useState } from 'react';
import type { Bridge, BridgeError, WorkDocument } from '../../bridge';
import { type PagesDesk, usePagesDesk } from '../pages/usePagesDesk';
import { type Action, failureOf, useAction } from '../printers/useAction';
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
  /** Back to the settings with the document as it was, once its corrected pages could not be made. */
  leaveAsItWas(): void;
  /** The corrected pages are being made. */
  isMaking: boolean;
  /** Why they could not be. */
  unmade: BridgeError | null;
  /** Tells whether something is typed that is not on the page yet. */
  noteDraft(isDraft: boolean): void;
  /** What would be lost without the open document. @param id Only when this one goes away. @returns null for nothing. */
  atRisk(id?: string): string | null;
  /** The corrections the open document holds, as they leave with a print. @returns null for none. */
  held(): string | null;
}

/** What the pages look like: the same after a correction and its undoing. */
const lookOf = ({ id, pages }: WorkDocument) => [id, ...pages.map(({ large, corrections }) => `${large} ${corrections}`)].join('\n');

const isCorrected = ({ pages }: WorkDocument) => pages.some(({ corrections }) => corrections > 0);

/** The words of the document to print, corrected before it is printed. The file itself is left alone. */
export function useCorrection(bridge: Bridge, file: OpenDocument, printerId: string | null, preview: Preview, print: () => void): Correction {
  const pages = usePagesDesk(bridge, 'print');
  const taking = useAction();
  const documentId = file.document?.id ?? null;
  const [openId, setOpenId] = useState<string | null>(null);
  const [askedId, setAskedId] = useState<string | null>(null);
  const [printing, setPrinting] = useState<{ id: string; printerId: string | null } | null>(null);
  const [isMaking, setMaking] = useState(false);
  const [unmade, setUnmade] = useState<BridgeError | null>(null);
  /** What the open document looks like: nothing has to be made again while the pages look the same. */
  const shown = useRef<{ id: string; look: string; isCorrected: boolean } | null>(null);
  /** The corrections the user went back without. */
  const givenUp = useRef<string | null>(null);
  const hasDraft = useRef(false);
  const isPrinting = printing !== null && printing.id === documentId;
  const { forget } = taking;
  const isReady = preview.isCurrent && !file.opening.isRunning;

  // What went wrong with a document says nothing of the next one.
  useEffect(() => {
    forget();
    setUnmade(null);
  }, [documentId, forget]);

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
    file.opening.forget();
    setUnmade(null);
    givenUp.current = null;
    void taking.run(async () => {
      const { document } = await bridge.call('pages.takeDocument', { id: documentId });
      if (document && shown.current?.id !== documentId) shown.current = { id: documentId, look: lookOf(document), isCorrected: isCorrected(document) };
      setOpenId(documentId);
    });
  };

  /** What went wrong with the words is not said again among the settings. */
  const close = () => {
    file.opening.forget();
    setUnmade(null);
    setOpenId(null);
  };

  const leave = async (isPrinted: boolean) => {
    if (!documentId || file.opening.isRunning) return;
    const document = await pages.settled().catch(() => null);
    // A change failed: the pages stay on the screen, with the reason.
    if (!document) return;
    const look = lookOf(document);
    if (look === shown.current?.look) {
      close();
      if (isPrinted) setPrinting({ id: documentId, printerId });
      return;
    }
    // The words stay on the screen until their pages are made, or to say why they are not.
    file.replace(documentId, async () => {
      setUnmade(null);
      setMaking(true);
      try {
        const made = await bridge.call('pages.toPrint', { desk: 'print' });
        shown.current = { id: made.id, look, isCorrected: isCorrected(document) };
        if (isPrinted) setPrinting({ id: made.id, printerId });
        return made;
      } catch (error) {
        setUnmade(failureOf(error));
        throw error;
      } finally {
        setMaking(false);
      }
    });
  };

  const held = () => (isThere(shown.current?.id) && shown.current?.isCorrected ? shown.current.look : null);
  const isThere = (id: string | undefined) => id !== undefined && (documentId === id || file.parts.some((part) => part.id === id));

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
    leaveAsItWas: () => {
      givenUp.current = pages.document && lookOf(pages.document);
      close();
    },
    isMaking,
    unmade,
    noteDraft: (isDraft) => {
      hasDraft.current = isDraft;
    },
    atRisk: (id) => {
      const holder = shown.current?.id;
      if (!isThere(holder) || (id !== undefined && id !== holder) || !pages.document) return null;
      const look = lookOf(pages.document);
      if (hasDraft.current) return `${look}\ndraft`;
      // Without the last ones, those the open document already holds are still there.
      if (look === givenUp.current) return held();
      return isCorrected(pages.document) ? look : null;
    },
    held,
  };
}
