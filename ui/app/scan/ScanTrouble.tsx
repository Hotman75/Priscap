import type { ReactNode } from 'react';
import type { ScanRun } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { counted } from '../print/wording';

interface Props {
  run: ScanRun;
  /** The pages that are safe. */
  pageCount: number;
  t: Translate;
  /** The buttons. */
  children?: ReactNode;
}

/** Why a scan ended early, what to do, and what is left of it. */
export function ScanTrouble({ run, pageCount, t, children }: Props) {
  if (!run.problem && (run.stage !== 'stopped' || pageCount === 0)) return null;
  return (
    <>
      {run.problem ? (
        <Message key={run.id} tone="blocked" title={t(`scan.problem.${run.problem}`)} text={t(`scan.problem.${run.problem}.text`)} />
      ) : (
        <Message key={run.id} tone="info" text={t('scan.stopped')} />
      )}
      {pageCount > 0 && <p>{counted('scan.kept', pageCount, t)}</p>}
      {children && <div className="run-actions">{children}</div>}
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
