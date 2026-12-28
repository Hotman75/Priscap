import type { LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import './empty-state.css';

interface Props {
  icon: LucideIcon;
  title: string;
  text: string;
  /** The buttons. */
  children?: ReactNode;
}

export function EmptyState({ icon: Icon, title, text, children }: Props) {
  return (
    <div className="empty-state">
      <Icon size={44} strokeWidth={1.5} aria-hidden />
      <h1>{title}</h1>
      <p>{text}</p>
      {children}
    </div>
  );
}
