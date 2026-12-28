import { ChevronDown, ChevronUp, Plus } from 'lucide-react';
import { type DragEvent, useState } from 'react';
import type { WorkPage } from '../../bridge';
import type { Translate } from '../../locales/translate';

interface Props {
  pages: readonly WorkPage[];
  chosenId: number;
  onChoose(id: number): void;
  /** Puts a page before another one, or at the end. */
  onMove?: (id: number, before: number | null) => void;
  onAdd?: () => void;
  t: Translate;
}

/** All the pages in order. Dragged with the mouse, or moved with the two buttons of the chosen one. */
export function PagesRail({ pages, chosenId, onChoose, onMove, onAdd, t }: Props) {
  const [draggedId, setDraggedId] = useState<number | null>(null);
  /** The page above which the dragged one would land. The number of pages for the end. */
  const [landing, setLanding] = useState<number | null>(null);

  const endDrag = () => {
    setDraggedId(null);
    setLanding(null);
  };
  const over = (event: DragEvent, index: number) => {
    if (draggedId === null) return;
    event.preventDefault();
    const { top, height } = event.currentTarget.getBoundingClientRect();
    setLanding(event.clientY < top + height / 2 ? index : index + 1);
  };
  const drop = (event: DragEvent) => {
    if (draggedId === null || landing === null) return;
    event.preventDefault();
    const from = pages.findIndex(({ id }) => id === draggedId);
    if (landing !== from && landing !== from + 1) onMove?.(draggedId, pages[landing]?.id ?? null);
    endDrag();
  };

  return (
    <ol className="preview-rail pages-rail" onDrop={drop}>
      {pages.map((page, index) => {
        const isChosen = page.id === chosenId;
        const number = String(index + 1);
        const isLast = index === pages.length - 1;
        return (
          <li
            key={page.id}
            draggable={onMove !== undefined}
            onDragStart={(event) => {
              event.dataTransfer.effectAllowed = 'move';
              setDraggedId(page.id);
            }}
            onDragOver={(event) => over(event, index)}
            onDragEnd={endDrag}
            data-dragged={page.id === draggedId || undefined}
            data-landing={draggedId === null ? undefined : landing === index ? 'before' : isLast && landing === pages.length ? 'after' : undefined}
          >
            <button type="button" aria-current={isChosen || undefined} aria-label={t('pages.page', { number })} onClick={() => onChoose(page.id)}>
              <span className="sheet">
                <img src={page.thumbnail} alt="" loading="lazy" draggable={false} />
              </span>
              {number}
            </button>
            {isChosen && onMove && pages.length > 1 && (
              <span className="pages-moves">
                <button
                  type="button"
                  className="icon-button"
                  aria-label={t('pages.moveUp')}
                  title={t('pages.moveUp')}
                  aria-disabled={index === 0 || undefined}
                  onClick={() => index > 0 && onMove(page.id, pages[index - 1]!.id)}
                >
                  <ChevronUp size={16} aria-hidden />
                </button>
                <button
                  type="button"
                  className="icon-button"
                  aria-label={t('pages.moveDown')}
                  title={t('pages.moveDown')}
                  aria-disabled={isLast || undefined}
                  onClick={() => !isLast && onMove(page.id, pages[index + 2]?.id ?? null)}
                >
                  <ChevronDown size={16} aria-hidden />
                </button>
              </span>
            )}
          </li>
        );
      })}
      {onAdd && (
        <li>
          <button type="button" className="pages-add" onClick={onAdd}>
            <Plus size={20} aria-hidden />
            {t('pages.add')}
          </button>
        </li>
      )}
    </ol>
  );
}
