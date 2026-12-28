import { ScanLine } from 'lucide-react';
import { Button } from '../../design-system/components/Button';
import { EmptyState } from '../../design-system/components/EmptyState';
import type { Translate } from '../../locales/translate';

interface Props {
  hasPrinter: boolean;
  onAddPrinter(): void;
  onOpenFile(): void;
  t: Translate;
}

/** There is nothing to scan with. */
export function ScannerMissing({ hasPrinter, onAddPrinter, onOpenFile, t }: Props) {
  return (
    <EmptyState icon={ScanLine} title={t(hasPrinter ? 'scan.noScanner.title' : 'print.noPrinter.title')} text={t(hasPrinter ? 'scan.noScanner.text' : 'scan.noPrinter.text')}>
      <Button kind="main" onClick={onAddPrinter}>
        {t('device.add')}
      </Button>
      {hasPrinter && <Button onClick={onOpenFile}>{t('scan.noScanner.open')}</Button>}
    </EmptyState>
  );
}
