import type { LucideIcon } from 'lucide-react';
import './empty-state.css';

export function EmptyState({ icon: Icon, title, text }: { icon: LucideIcon; title: string; text: string }) {
  return (
    <div className="empty-state">
      <Icon size={44} strokeWidth={1.5} aria-hidden />
      <h1>{title}</h1>
      <p>{text}</p>
    </div>
  );
}
