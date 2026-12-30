import { ChevronLeft } from 'lucide-react';
import type { ReactNode } from 'react';
import { Button } from './Button';
import './page.css';

interface Props {
  title: string;
  intro?: string;
  back?: { text: string; onPress(): void };
  /** For drawings side by side. */
  isWide?: boolean;
  children: ReactNode;
}

/** A single column to read from top to bottom. */
export function Page({ title, intro, back, isWide = false, children }: Props) {
  return (
    <div className={isWide ? 'page page-wide' : 'page'}>
      {back && (
        <Button kind="quiet" className="page-back" onClick={back.onPress}>
          <ChevronLeft size={18} aria-hidden />
          {back.text}
        </Button>
      )}
      <h1>{title}</h1>
      {intro && <p className="page-intro">{intro}</p>}
      {children}
    </div>
  );
}

/** @param titleId For what is described by the title from further down. */
export function PageGroup({ title, titleId, children }: { title: string; titleId?: string; children: ReactNode }) {
  return (
    <section className="page-group">
      <h2 id={titleId}>{title}</h2>
      {children}
    </section>
  );
}
