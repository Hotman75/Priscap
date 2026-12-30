import { ChevronLeft, Eye, type LucideIcon, Redo2, TextCursorInput, Undo2, ZoomIn, ZoomOut } from 'lucide-react';
import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { BridgeError, EditableWord, WorkDocument } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import '../../design-system/components/icon-button.css';
import type { Translate } from '../../locales/translate';
import { PagePicture } from '../pages/PagePicture';
import { PagesRail } from '../pages/PagesRail';
import type { PagesDesk } from '../pages/usePagesDesk';
import { useUndoKeys } from '../pages/useUndoKeys';
import { counted } from '../print/wording';
import '../print/preview-pane.css';
import '../pages/pages-pane.css';
import { usePrinters } from '../printers/printers';
import './correct-screen.css';
import { nearest } from './place';
import { useWords } from './useWords';
import { useWriting } from './useWriting';
import { WordButtons } from './WordButtons';
import { WordField } from './WordField';

const zooms = [1, 1.5, 2, 3, 4] as const;

interface Props {
  desk: PagesDesk;
  document: WorkDocument;
  title: string;
  /** Where the way back leads, in words. */
  back: string;
  action: { text: string; icon: LucideIcon; isDisabled: boolean; run(): void };
  onBack(): void;
  /** Nothing changes meanwhile, for the reason said by {@link Props.busyText}. */
  isBusy?: boolean;
  busyText?: string;
  /** Told whether something is typed that is not on the page yet. */
  onDraft?(isDraft: boolean): void;
  /** The corrected pages could not be made, or another file not be opened. */
  failure?: BridgeError | null;
  /** The way out when the corrected pages cannot be made. */
  onLeaveAsItWas?(): void;
  t: Translate;
}

/** The pages of a document, whose words are written again right where they stand. */
export function CorrectScreen({ desk, document, title, back, action, onBack, isBusy: isHeld = false, busyText, onDraft, failure: unmade, onLeaveAsItWas, t }: Props) {
  const { bridge } = usePrinters();
  const { pages, undo, redo } = document;
  const place = Math.max(pages.findIndex(({ id }) => id === desk.chosenId), 0);
  // The screen is only shown with pages.
  const page = pages[place]!;
  const [zoom, setZoom] = useState(0);
  const [showsBefore, setShowsBefore] = useState(false);
  const { words, isCurrent, failure, retry } = useWords(bridge, desk.kind, page);
  const writing = useWriting(desk, page);
  const stage = useRef<HTMLDivElement>(null);
  /** Chosen before its place on the page as it looks now was known. */
  const [wanted, setWanted] = useState<EditableWord | null>(null);
  const lastWord = useRef<EditableWord | null>(null);
  const openIndex = writing.word?.index ?? null;
  const number = String(place + 1);
  const before = showsBefore ? page.uncorrected : null;
  const corrections = pages.reduce((sum, each) => sum + each.corrections, 0);
  const Icon = action.icon;
  const isBusy = isHeld || writing.isBusy;
  const isDraft = writing.word !== null && (writing.text.trim() !== writing.word.text || writing.font !== '');

  useEffect(() => {
    onDraft?.(isDraft);
    return () => onDraft?.(false);
  }, [isDraft]);

  // Another tab closes this screen: what was typed goes on the page, as when going to another word.
  const layDraft = useRef(() => {});
  layDraft.current = () => {
    if (isDraft && !writing.isBusy) void writing.apply();
  };
  useEffect(() => () => layDraft.current(), []);

  // The keyboard goes on from the word that was just left.
  useLayoutEffect(() => {
    if (writing.word) lastWord.current = writing.word;
    else if (lastWord.current && words) {
      const next = nearest(words.words, lastWord.current);
      // It may be gone from the page, or somebody may have moved on.
      if (window.document.activeElement?.contains(stage.current)) stage.current?.querySelector<HTMLElement>(`[data-word="${next?.index}"]`)?.focus();
      if (isCurrent) lastWord.current = null;
    }
  }, [writing.word, words, isCurrent]);

  // A correction may have moved the words and changed their numbers.
  useEffect(() => {
    if (!wanted || !isCurrent || !words || isHeld || desk.editing.isRunning) return;
    setWanted(null);
    const word = nearest(words.words.filter(({ text }) => text === wanted.text), wanted);
    if (word) writing.open(word);
  }, [wanted, isCurrent, words, isHeld, desk.editing.isRunning, writing.open]);

  const cancel = () => {
    setWanted(null);
    writing.cancel();
    desk.editing.forget();
  };
  const edit = (command: 'pages.undo' | 'pages.redo') => {
    cancel();
    writing.forget();
    desk.edit(command, {});
  };
  useUndoKeys(!isBusy, () => undo && edit('pages.undo'), () => redo && edit('pages.redo'));

  // What was typed is not lost by going elsewhere.
  const afterwards = async (next: () => void) => {
    if (!isBusy && (await writing.apply())) next();
  };
  const open = (word: EditableWord) => {
    if (isBusy) return;
    if (!writing.word) {
      desk.editing.forget();
      writing.forget();
      setWanted(word);
    } else void afterwards(() => setWanted(word));
  };
  const choose = (id: number) =>
    void afterwards(() => {
      setWanted(null);
      writing.forget();
      setShowsBefore(false);
      desk.choose(id);
    });

  const tool = (label: string, ToolIcon: LucideIcon, act: () => void, isDisabled: boolean) => (
    <button type="button" className="icon-button" aria-label={label} title={label} aria-disabled={isDisabled || undefined} onClick={isDisabled ? undefined : act}>
      <ToolIcon size={18} aria-hidden />
    </button>
  );
  const help = writing.isBusy
    ? t('correct.running')
    : isHeld
    ? busyText
    : !words || (wanted && !isCurrent)
      ? failure
        ? ''
        : t('correct.reading')
      : corrections > 0
        ? counted('correct.count', corrections, t)
        : words.words.length === 0
          ? t('correct.none')
          : t('correct.help');

  return (
    <section className="correct" aria-label={t('correct.title')}>
      <header>
        <div className="correct-name">
          <Button kind="quiet" onClick={() => void afterwards(onBack)}>
            <ChevronLeft size={18} aria-hidden />
            {back}
          </Button>
          <h1 title={title}>{title}</h1>
        </div>
        <Button kind="main" disabled={action.isDisabled || isBusy} onClick={() => void afterwards(action.run)}>
          <Icon size={18} aria-hidden />
          {action.text}
        </Button>
      </header>
      <div className="preview pages">
        <header>
          <span className="correct-help" role="status">
            <TextCursorInput size={18} aria-hidden />
            {help}
          </span>
          {page.uncorrected && (
            <Button kind="quiet" aria-pressed={showsBefore} disabled={isBusy} onClick={() => void afterwards(() => setShowsBefore(!showsBefore))}>
              <Eye size={18} aria-hidden />
              {t('pages.original')}
            </Button>
          )}
          <span className="pages-tools">
            {tool(undo ? t(`pages.undo.${undo}`) : t('pages.undo'), Undo2, () => edit('pages.undo'), !undo || isBusy)}
            {tool(redo ? t(`pages.redo.${redo}`) : t('pages.redo'), Redo2, () => edit('pages.redo'), !redo || isBusy)}
          </span>
          <span className="pages-tools">
            {tool(t('print.zoomOut'), ZoomOut, () => setZoom(zoom - 1), zoom === 0)}
            {tool(t('print.zoomIn'), ZoomIn, () => setZoom(zoom + 1), zoom === zooms.length - 1)}
          </span>
        </header>
        <div className="pages-stage" ref={stage}>
          {desk.editing.failure && <Message tone="blocked" isBanner text={t(desk.editing.failure.code, desk.editing.failure.parameters)} />}
          {unmade && (
            <Message tone="blocked" isBanner text={t(unmade.code, unmade.parameters)}>
              {onLeaveAsItWas && <Button onClick={onLeaveAsItWas}>{t('correct.leaveAsItWas')}</Button>}
            </Message>
          )}
          {failure && (
            <Message isBanner text={t(failure.code, failure.parameters)}>
              <Button onClick={retry}>{t('print.retry')}</Button>
            </Message>
          )}
          {writing.isTight && (
            <Message isBanner text={t('correct.tight')}>
              <Button disabled={isBusy} onClick={() => edit('pages.undo')}>{t('correct.tight.undo')}</Button>
              <Button kind="quiet" onClick={writing.forget}>
                {t('correct.tight.keep')}
              </Button>
            </Message>
          )}
          <PagePicture
            key={page.id}
            url={before ?? page.large}
            ratio={page.width / page.height}
            text={t(before ? 'correct.before' : 'pages.page', { number })}
            zoom={zooms[zoom]}
            label={t('pages.page', { number })}
          >
            {words && !before && <WordButtons words={words.words} openIndex={openIndex} onOpen={open} t={t} />}
            {words && !before && writing.word && (
              <WordField
                key={writing.word.index}
                word={writing.word}
                text={writing.text}
                font={writing.font}
                fonts={words.fonts}
                isBusy={isBusy}
                onText={writing.setText}
                onFont={writing.setFont}
                onApply={() => void afterwards(() => {})}
                onCancel={cancel}
                t={t}
              />
            )}
          </PagePicture>
        </div>
        <PagesRail pages={pages} chosenId={page.id} onChoose={choose} t={t} />
      </div>
    </section>
  );
}
