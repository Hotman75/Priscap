import type { ReactNode } from 'react';
import type { ScanRun } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { counted } from '../print/wording';

interface Props {
  run: ScanRun;
  /** The pages that are safe. */
  pageCount: number;
  /** Whether the printer also reads without its feeder. */
  hasGlass: boolean;
  /** How to clear the feeder. */
  onGuide(): void;
  t: Translate;
  /** The buttons. */
  children?: ReactNode;
}

/** The sheet at fault may have been read while it was crumpling. */
const spoiling: ReadonlySet<ScanRun['problem']> = new Set<ScanRun['problem']>(['feederJam', 'feederMisfeed', 'feederOpen']);

/** What worn or dirty rollers do. */
const feeding: ReadonlySet<ScanRun['problem']> = new Set<ScanRun['problem']>(['feederJam', 'feederMisfeed']);

/** From then on it is no accident any more: what to do shows without being asked for. */
const REPEATED = 2;

/** Why a scan ended early, what to do, and what is left of it. */
export function ScanTrouble({ run, pageCount, hasGlass, onGuide, t, children }: Props) {
  if (!run.problem && (run.stage !== 'stopped' || pageCount === 0)) return null;
  return (
    <>
      {run.problem ? (
        <Message key={run.id} tone="blocked" title={t(`scan.problem.${run.problem}`)} text={t(`scan.problem.${run.problem}.text`)} />
      ) : (
        <Message key={run.id} tone="info" text={t('scan.stopped')} />
      )}
      {pageCount > 0 && <p>{counted('scan.kept', pageCount, t)}</p>}
      {pageCount > 0 && run.pagesRead > 0 && spoiling.has(run.problem) && <p>{t('scan.kept.check')}</p>}
      {(children || feeding.has(run.problem)) && (
        <div className="run-actions">
          {feeding.has(run.problem) && <Button onClick={onGuide}>{t('guide.open')}</Button>}
          {children}
        </div>
      )}
      {feeding.has(run.problem) && (
        <details key={`rollers-${run.id}`} className="disclosure" open={run.feederIncidents >= REPEATED}>
          <summary>{run.feederIncidents >= REPEATED ? t('scan.rollers.again', { count: String(run.feederIncidents) }) : t('scan.rollers')}</summary>
          <p>{t('scan.rollers.text')}</p>
          {hasGlass && <p>{t('scan.rollers.meanwhile')}</p>}
          <p>{t('scan.rollers.worn')}</p>
        </details>
      )}
      {run.code && (
        <details className="disclosure">
          <summary>{t('scan.details')}</summary>
          <p>
            <code>{run.code}</code>
          </p>
        </details>
      )}
    </>
  );
}
