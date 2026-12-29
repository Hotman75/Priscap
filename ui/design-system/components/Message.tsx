import { CircleCheck, CircleX, Info, TriangleAlert } from 'lucide-react';
import type { ReactNode } from 'react';
import './message.css';

const icons = { info: Info, ok: CircleCheck, warning: TriangleAlert, blocked: CircleX };

interface Props {
  tone?: keyof typeof icons;
  title?: string;
  text?: string;
  /** Under the top bar, over the whole width. */
  isBanner?: boolean;
  /** Part of the screen like any other: not read aloud by itself. */
  isQuiet?: boolean;
  /** The buttons. */
  children?: ReactNode;
}

/** Says what happened and what to do. Read aloud by screen readers when it appears. */
export function Message({ tone = 'warning', title, text, isBanner = false, isQuiet = false, children }: Props) {
  const Icon = icons[tone];
  return (
    <div
      className={`message message-${tone}${isBanner ? ' message-banner' : ''}`}
      role={isQuiet ? undefined : tone === 'info' || tone === 'ok' ? 'status' : 'alert'}
    >
      <Icon size={18} aria-hidden />
      <div className="message-body">
        {title && <b>{title}</b>}
        {text && <p>{text}</p>}
      </div>
      {children && <div className="message-actions">{children}</div>}
    </div>
  );
}
