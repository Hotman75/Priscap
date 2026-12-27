import { TriangleAlert } from 'lucide-react';
import './message.css';

/** Says what happened and what to do. Read aloud by screen readers when it appears. */
export function Message({ text }: { text: string }) {
  return (
    <div className="message" role="alert">
      <TriangleAlert size={18} aria-hidden />
      <p>{text}</p>
    </div>
  );
}
