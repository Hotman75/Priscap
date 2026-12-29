import { type ReactNode, useId } from 'react';
import { usePreferences } from '../preferences/preferences';
import type { Verdict } from './costWording';

/** An offer to compare: its two fields, then what it would change. */
export function OfferCard({ title, verdict, children }: { title: string; verdict: Verdict | null; children: ReactNode }) {
  const { t } = usePreferences();
  const titleId = useId();
  return (
    <section className="cost-card" aria-labelledby={titleId}>
      <h2 id={titleId}>{title}</h2>
      <div className="cost-fields">{children}</div>
      <div role="status">
        {verdict && <p className="cost-verdict">{verdict.title}</p>}
        <p className="page-note">{verdict ? verdict.text : t('costs.fill')}</p>
      </div>
    </section>
  );
}
