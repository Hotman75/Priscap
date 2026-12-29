import type { ReactNode } from 'react';
import '../print/print-screen.css';

interface Props {
  title: string;
  /** Beside the title. */
  actions?: ReactNode;
  /** The main button, always in sight, and a word on what it will do. */
  start?: ReactNode;
  note?: string;
  /** What the stage shows, for screen readers. */
  stageLabel: string;
  stage: ReactNode;
  children: ReactNode;
}

/** The settings on the left, the pages on the right: the same places as for printing. */
export function Workbench({ title, actions, start, note, stageLabel, stage, children }: Props) {
  return (
    <div className="print">
      <aside className="print-panel">
        <header>
          <h1 title={title}>{title}</h1>
          {actions}
        </header>
        <div className="print-panel-body scroll-hint">{children}</div>
        {start && (
          <footer>
            {start}
            {note && <p>{note}</p>}
          </footer>
        )}
      </aside>
      <section className="print-stage" aria-label={stageLabel}>
        <div className="print-stage-body">{stage}</div>
      </section>
    </div>
  );
}
