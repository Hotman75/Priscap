import { Crop, Redo2, RotateCcw, RotateCw, Trash2, Undo2, ZoomIn, ZoomOut } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import type { WorkDocument, WorkPage } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { counted } from '../print/wording';
import '../../design-system/components/icon-button.css';
import '../print/preview-pane.css';
import { CropPane } from './CropPane';
import { PagePicture } from './PagePicture';
import { PagesRail } from './PagesRail';
import './pages-pane.css';
import type { PagesDesk } from './usePagesDesk';
import { useUndoKeys } from './useUndoKeys';

const zooms = [1, 1.5, 2, 3, 4] as const;

interface Props {
  desk: PagesDesk;
  document: WorkDocument;
  /** Pages are still coming, or are being printed: they can be looked at, not changed. */
  isReadOnly?: boolean;
  /** Offers to scan more. */
  onAdd?: () => void;
  t: Translate;
}

const isTouched = ({ isStraightened, crop }: WorkPage) => isStraightened || crop !== null;

/** The scanned pages: one large, all of them in a column, and what can be done with them. */
export function PagesPane({ desk, document, isReadOnly = false, onAdd, t }: Props) {
  const { pages, undo, redo } = document;
  const [chosenId, setChosenId] = useState<number | null>(null);
  const [zoom, setZoom] = useState(0);
  const [showsOriginal, setShowsOriginal] = useState(false);
  const [croppedId, setCroppedId] = useState<number | null>(null);
  const place = Math.max(pages.findIndex(({ id }) => id === chosenId), 0);
  const page = pages[place];

  // The page that has just come in is the one to look at. One brought back or moved to the end has been seen before.
  const seen = useRef(new Set(pages.map(({ id }) => id)));
  useEffect(() => {
    const lastId = pages.at(-1)?.id;
    if (lastId !== undefined && !seen.current.has(lastId)) setChosenId(lastId);
    for (const { id } of pages) seen.current.add(id);
  }, [pages]);

  useUndoKeys(!isReadOnly && croppedId === null, () => undo && desk.edit('pages.undo', {}), () => redo && desk.edit('pages.redo', {}));

  if (!page) {
    return (
      <div className="pages-empty">
        <p>{t('pages.none')}</p>
        {undo && <Button onClick={() => desk.edit('pages.undo', {})}>{t(`pages.undo.${undo}`)}</Button>}
        {onAdd && <Button onClick={onAdd}>{t('pages.add')}</Button>}
      </div>
    );
  }

  const number = String(place + 1);
  const ids = [page.id];
  const choose = (id: number) => {
    setChosenId(id);
    setShowsOriginal(false);
  };
  const remove = () => {
    // The next one takes its place, or the one before at the end.
    setChosenId((pages[place + 1] ?? pages[place - 1])?.id ?? null);
    desk.edit('pages.delete', { pages: ids });
  };

  if (!isReadOnly && croppedId === page.id) {
    return (
      <CropPane
        page={page}
        number={number}
        onApply={(frame) => {
          desk.edit('pages.crop', { pages: ids, frame });
          setCroppedId(null);
        }}
        onCancel={() => setCroppedId(null)}
        t={t}
      />
    );
  }

  const tool = (label: string, Icon: typeof Crop, act: () => void, isDisabled = false) => (
    <button type="button" className="icon-button" aria-label={label} title={label} aria-disabled={isDisabled || undefined} onClick={isDisabled ? undefined : act}>
      <Icon size={18} aria-hidden />
    </button>
  );
  // Told even from another page. It is only deleted once seen.
  const blank = page.isBlank ? page : pages.find(({ isBlank }) => isBlank);
  const seemsStuck = ({ id, isStuck }: WorkPage) => isStuck && !desk.wholeIds.includes(id);
  const stuck = seemsStuck(page) ? page : pages.find(seemsStuck);
  const original = showsOriginal ? page.original : null;

  return (
    <div className="preview pages">
      <header>
        <span role="status">{pages.some(isTouched) ? counted('pages.tidied', pages.length, t) : counted('print.pageCount', pages.length, t)}</span>
        {!isReadOnly && (
          <span className="pages-tools" role="toolbar" aria-label={t('pages.tools', { number })}>
            {tool(t('pages.turnLeft'), RotateCcw, () => desk.edit('pages.turn', { pages: ids, quarterTurns: -1 }))}
            {tool(t('pages.turnRight'), RotateCw, () => desk.edit('pages.turn', { pages: ids, quarterTurns: 1 }))}
            {tool(t('pages.crop'), Crop, () => setCroppedId(page.id))}
            {tool(t('pages.delete'), Trash2, remove)}
          </span>
        )}
        {!isReadOnly && (
          <span className="pages-tools">
            {tool(undo ? t(`pages.undo.${undo}`) : t('pages.undo'), Undo2, () => desk.edit('pages.undo', {}), !undo)}
            {tool(redo ? t(`pages.redo.${redo}`) : t('pages.redo'), Redo2, () => desk.edit('pages.redo', {}), !redo)}
          </span>
        )}
        <span className="pages-tools">
          {tool(t('print.zoomOut'), ZoomOut, () => setZoom(zoom - 1), zoom === 0)}
          {tool(t('print.zoomIn'), ZoomIn, () => setZoom(zoom + 1), zoom === zooms.length - 1)}
        </span>
      </header>
      <div className="pages-stage">
        {desk.editing.failure && <Message tone="blocked" isBanner text={t(desk.editing.failure.code, desk.editing.failure.parameters)} />}
        {!isReadOnly && stuck && (
          <Message isBanner text={t('pages.stuck', { number: String(pages.indexOf(stuck) + 1) })}>
            {stuck === page ? (
              <>
                <Button onClick={remove}>{t('pages.delete')}</Button>
                <Button kind="quiet" onClick={() => desk.keepWhole(page.id)}>{t('pages.stuck.keep')}</Button>
              </>
            ) : <Button onClick={() => choose(stuck.id)}>{t('pages.seePage', { number: String(pages.indexOf(stuck) + 1) })}</Button>}
          </Message>
        )}
        {!isReadOnly && blank && (
          <Message tone="info" isBanner text={t('pages.blank', { number: String(pages.indexOf(blank) + 1) })}>
            {blank === page ? <Button onClick={remove}>{t('pages.delete')}</Button> : <Button onClick={() => choose(blank.id)}>{t('pages.seePage', { number: String(pages.indexOf(blank) + 1) })}</Button>}
          </Message>
        )}
        {!isReadOnly && page.suggestion && !page.crop && (
          <Message tone="info" isBanner text={t('pages.suggestion')}>
            <Button onClick={() => setCroppedId(page.id)}>{t('pages.suggestion.see')}</Button>
          </Message>
        )}
        <PagePicture
          key={page.id}
          url={original ?? page.large}
          ratio={page.width / page.height}
          text={t(original ? 'pages.originalOf' : 'pages.page', { number })}
          zoom={zooms[zoom]}
          label={t('pages.page', { number })}
        />
        {page.original && (
          <Button kind="quiet" className="pages-original" aria-pressed={showsOriginal} onClick={() => setShowsOriginal(!showsOriginal)}>
            {t('pages.original')}
          </Button>
        )}
      </div>
      <PagesRail
        pages={pages}
        chosenId={page.id}
        onChoose={choose}
        onMove={isReadOnly ? undefined : (id, before) => desk.edit('pages.move', { pages: [id], before })}
        onAdd={isReadOnly ? undefined : onAdd}
        t={t}
      />
    </div>
  );
}
