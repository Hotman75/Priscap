import { ZoomIn, ZoomOut } from 'lucide-react';
import { type CSSProperties, useState } from 'react';
import type { PrintPreview } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { Sheet, sheetRatio } from './Sheet';
import '../../design-system/components/icon-button.css';
import './preview-pane.css';

const zooms = [1, 1.5, 2, 3, 4] as const;

interface Props {
  preview: PrintPreview;
  isCurrent: boolean;
  /** The sheet in sight, counted from 0. */
  place: number;
  onPlace(place: number): void;
  t: Translate;
}

/** The sheets as they will come out. */
export function PreviewPane({ preview, isCurrent, place, onPlace, t }: Props) {
  const [zoom, setZoom] = useState(0);
  const { sheets } = preview;
  const sheet = sheets[place];
  if (!sheet) return null;

  const isTwoSided = sheets.some(({ back }) => back !== null);
  const number = String(place + 1);
  const size = {
    '--ratio': sheetRatio(preview, sheet.isSideways),
    '--count': isTwoSided ? 2 : 1,
    '--zoom': zooms[zoom],
  } as CSSProperties;

  return (
    <div className="preview" aria-busy={!isCurrent}>
      <header>
        <span role="status">
          {t('print.sheetOf', { number, count: String(sheets.length) })}
          {isTwoSided && `, ${t('print.frontAndBack')}`}
        </span>
        <button type="button" className="icon-button" aria-label={t('print.zoomOut')} aria-disabled={zoom === 0} onClick={() => setZoom(Math.max(zoom - 1, 0))}>
          <ZoomOut size={18} aria-hidden />
        </button>
        <button type="button" className="icon-button" aria-label={t('print.zoomIn')} aria-disabled={zoom === zooms.length - 1} onClick={() => setZoom(Math.min(zoom + 1, zooms.length - 1))}>
          <ZoomIn size={18} aria-hidden />
        </button>
      </header>
      {/* Reached by the keyboard, to scroll through an enlarged page. */}
      <div className="preview-table" style={size} tabIndex={0} role="group" aria-label={t('print.preview')}>
        <div>
          <Sheet url={sheet.front} preview={preview} isSideways={sheet.isSideways} text={t('print.front', { number })} />
          {isTwoSided && <Sheet url={sheet.back} preview={preview} isSideways={sheet.isSideways} text={t(sheet.back ? 'print.back' : 'print.blankBack', { number })} />}
        </div>
      </div>
      {sheets.length > 1 && (
        <ol className="preview-rail">
          {sheets.map((each, index) => (
            <li key={index}>
              <button type="button" aria-current={index === place || undefined} aria-label={t('print.sheet', { number: String(index + 1) })} onClick={() => onPlace(index)}>
                <span className="preview-thumbnails" aria-hidden>
                  <Sheet url={each.front} preview={preview} isSideways={each.isSideways} text="" isLazy />
                  {isTwoSided && <Sheet url={each.back} preview={preview} isSideways={each.isSideways} text="" isLazy />}
                </span>
                {index + 1}
              </button>
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}
