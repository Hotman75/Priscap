import { type CSSProperties, type KeyboardEvent, type PointerEvent, useRef, useState } from 'react';
import type { CropFrame, WorkPage } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import type { Translate } from '../../locales/translate';
import './crop-pane.css';
import { type Corner, corners, isWhole, moveCorner, placeOf, slide, wholePage } from './frame';
import { PagePicture } from './PagePicture';

const arrows: Readonly<Record<string, readonly [number, number]>> = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };

interface Props {
  page: WorkPage;
  number: string;
  /** @param frame Null for the whole page. */
  onApply(frame: CropFrame | null): void;
  onCancel(): void;
  t: Translate;
}

/** The whole page with a frame to adjust. What is outside is hidden, never lost. */
export function CropPane({ page, number, onApply, onCancel, t }: Props) {
  const [frame, setFrame] = useState<CropFrame>(page.crop ?? page.suggestion ?? wholePage);
  const area = useRef<HTMLSpanElement>(null);
  const held = useRef<{ x: number; y: number; frame: CropFrame } | null>(null);

  const hold = (event: PointerEvent<HTMLElement>) => {
    if (event.button !== 0) return;
    event.currentTarget.setPointerCapture(event.pointerId);
    held.current = { x: event.clientX, y: event.clientY, frame };
  };
  const drag = (event: PointerEvent, move: (from: CropFrame, x: number, y: number) => CropFrame) => {
    const from = held.current;
    if (!from) return;
    const { width, height } = area.current!.getBoundingClientRect();
    setFrame(move(from.frame, (event.clientX - from.x) / width, (event.clientY - from.y) / height));
  };
  const release = () => (held.current = null);
  const press = (event: KeyboardEvent, move: (from: CropFrame, x: number, y: number) => CropFrame) => {
    const arrow = arrows[event.key];
    if (!arrow) return;
    event.preventDefault();
    const step = event.shiftKey ? 0.05 : 0.01;
    setFrame((from) => move(from, arrow[0] * step, arrow[1] * step));
  };
  const handlers = (move: (from: CropFrame, x: number, y: number) => CropFrame) => ({
    onPointerDown: hold,
    onPointerMove: (event: PointerEvent) => drag(event, move),
    onPointerUp: release,
    onPointerCancel: release,
    onKeyDown: (event: KeyboardEvent) => press(event, move),
  });
  const pull = (corner: Corner) => (from: CropFrame, x: number, y: number) => {
    const start = placeOf(from, corner);
    return moveCorner(from, corner, start.x + x, start.y + y);
  };

  const place = { '--left': frame.left, '--top': frame.top, '--width': frame.width, '--height': frame.height } as CSSProperties;
  const isSideways = page.width > page.height;

  return (
    <div className="preview crop" onKeyDown={(event) => event.key === 'Escape' && onCancel()}>
      <header>
        <span>{t('pages.crop.text')}</span>
        <Button onClick={onCancel}>{t('pages.crop.cancel')}</Button>
        <Button disabled={isWhole(frame)} onClick={() => setFrame(wholePage)}>
          {t('pages.crop.whole')}
        </Button>
        <Button kind="main" onClick={() => onApply(isWhole(frame) ? null : frame)}>
          {t('pages.crop.apply')}
        </Button>
      </header>
      <PagePicture url={page.whole} ratio={isSideways ? Math.SQRT2 : Math.SQRT1_2} text={t('pages.page', { number })} label={t('pages.crop.of', { number })}>
        <span ref={area} className="crop-area" style={place}>
          <button type="button" className="crop-frame" aria-label={t('pages.crop.frame')} {...handlers(slide)} />
          {corners.map((corner) => (
            <button key={corner} type="button" className={`crop-corner crop-${corner}`} aria-label={t(`pages.crop.${corner}`)} {...handlers(pull(corner))} />
          ))}
        </span>
      </PagePicture>
    </div>
  );
}
