import type { CSSProperties } from 'react';
import type { PrintPreview } from '../../bridge';

interface Props {
  /** Null for a side left blank. */
  url: string | null;
  preview: PrintPreview;
  isSideways: boolean;
  text: string;
  isLazy?: boolean;
}

export const sheetRatio = ({ sheetWidth, sheetHeight }: PrintPreview, isSideways: boolean) =>
  isSideways ? sheetHeight / sheetWidth : sheetWidth / sheetHeight;

/** One side of a sheet, the way it is read. The pictures always stand upright, as the printer gets them. */
export function Sheet({ url, preview, isSideways, text, isLazy = false }: Props) {
  const { sheetWidth, sheetHeight } = preview;
  const turned: CSSProperties = {
    width: `${(sheetWidth / sheetHeight) * 100}%`,
    height: `${(sheetHeight / sheetWidth) * 100}%`,
    transform: 'translate(-50%, -50%) rotate(90deg)',
  };
  // The browser keeps the former picture until the next one is there: it must not be shown in a sheet of another shape.
  const ratio = String(sheetRatio(preview, isSideways));
  return (
    <span className="sheet" style={{ aspectRatio: ratio }} role={url ? undefined : 'img'} aria-label={url ? undefined : text}>
      {url && <img key={`${ratio} ${isSideways}`} src={url} alt={text} loading={isLazy ? 'lazy' : undefined} draggable={false} className={isSideways ? 'sheet-turned' : undefined} style={isSideways ? turned : undefined} />}
    </span>
  );
}
