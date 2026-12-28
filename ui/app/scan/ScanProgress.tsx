import type { ScanRun } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Progress } from '../../design-system/components/Progress';
import type { Translate } from '../../locales/translate';

interface Props {
  run: ScanRun;
  pageCount: number;
  onStop(): void;
  t: Translate;
}

/** While pages come in. */
export function ScanProgress({ run, pageCount, onStop, t }: Props) {
  const isStopping = run.stage === 'stopping';
  return (
    <div className="run">
      <p className="run-printer">{t('scan.on', { printer: run.printerName })}</p>
      <Progress text={isStopping ? t('scan.stopping') : t('scan.page', { number: String(pageCount + 1) })} />
      <div className="run-actions">
        <Button disabled={isStopping} onClick={onStop}>
          {t('scan.stop')}
        </Button>
      </div>
    </div>
  );
}
