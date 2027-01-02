import { ChevronRight, type LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import './list.css';

export function List({ label, children }: { label?: string; children: ReactNode }) {
  return (
    <ul className="list" aria-label={label}>
      {children}
    </ul>
  );
}

interface RowProps {
  icon?: LucideIcon;
  title: ReactNode;
  note?: string;
  /** Makes the whole row a button. */
  onPress?(): void;
  isDisabled?: boolean;
  /** At the end of the row: a value, or buttons. */
  children?: ReactNode;
}

export function Row({ icon: Icon, title, note, onPress, isDisabled, children }: RowProps) {
  const content = (
    <>
      {Icon && <Icon size={20} strokeWidth={1.75} aria-hidden />}
      <span className="row-text">
        {title}
        {note && <small>{note}</small>}
      </span>
      {children}
    </>
  );
  return (
    <li>
      {onPress ? (
        <button type="button" className="row" onClick={isDisabled ? undefined : onPress} aria-disabled={isDisabled || undefined}>
          {content}
          <ChevronRight size={16} aria-hidden />
        </button>
      ) : (
        <div className="row">{content}</div>
      )}
    </li>
  );
}
