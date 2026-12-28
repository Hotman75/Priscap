import type { LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import './stage-hint.css';

interface Props {
  icon: LucideIcon;
  title: string;
  text: string;
  children?: ReactNode;
}

/** What to do before there is anything to show. */
export function StageHint({ icon: Icon, title, text, children }: Props) {
  return (
    <div className="stage-hint">
      <Icon size={44} strokeWidth={1.5} aria-hidden />
      <h2>{title}</h2>
      <p>{text}</p>
      {children}
    </div>
  );
}
