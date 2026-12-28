import { useState } from 'react';
import { PrinterDrawing } from './PrinterDrawing';

/** The picture the printer has of itself, or a drawing. The name is always written beside. */
export function PrinterPicture({ url }: { url: string | null }) {
  const [failedUrl, setFailedUrl] = useState<string | null>(null);
  return (
    <div className="plinth">
      {url && url !== failedUrl ? <img src={url} alt="" onError={() => setFailedUrl(url)} /> : <PrinterDrawing />}
    </div>
  );
}
