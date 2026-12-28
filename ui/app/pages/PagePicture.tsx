import { type CSSProperties, type ReactNode, useState } from 'react';

interface Props {
  url: string;
  /** What screen readers say of it. */
  text: string;
  /** Expected width over height, until the picture itself tells. */
  ratio: number;
  zoom?: number;
  label: string;
  /** Drawn over the picture. */
  children?: ReactNode;
}

/** One page as large as the room allows, which scrolls once enlarged. */
export function PagePicture({ url, text, ratio, zoom = 1, label, children }: Props) {
  const [loaded, setLoaded] = useState<{ url: string; ratio: number } | null>(null);
  const size = { '--ratio': loaded?.url === url ? loaded.ratio : ratio, '--count': 1, '--zoom': zoom } as CSSProperties;

  return (
    <div className="preview-table" style={size} tabIndex={0} role="group" aria-label={label}>
      <div>
        <span className="sheet page-picture">
          <img
            src={url}
            alt={text}
            draggable={false}
            onLoad={({ currentTarget: { naturalWidth, naturalHeight } }) => naturalHeight > 0 && setLoaded({ url, ratio: naturalWidth / naturalHeight })}
          />
          {children}
        </span>
      </div>
    </div>
  );
}
