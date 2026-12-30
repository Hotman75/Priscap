import { Copy, Printer, X } from 'lucide-react';
import { useState } from 'react';
import { Button } from '../../design-system/components/Button';
import { ConfirmDialog } from '../../design-system/components/ConfirmDialog';
import { Message } from '../../design-system/components/Message';
import { Progress } from '../../design-system/components/Progress';
import '../../design-system/components/icon-button.css';
import { CorrectButton } from '../correct/CorrectButton';
import { CorrectScreen } from '../correct/CorrectScreen';
import type { GuideKind } from '../guides/guides';
import { PagesPane } from '../pages/PagesPane';
import { StageHint } from '../pages/StageHint';
import { Workbench } from '../pages/Workbench';
import { usePreferences } from '../preferences/preferences';
import { AnswerNotices } from '../print/AnswerNotices';
import { RunPanel } from '../print/RunPanel';
import { counted } from '../print/wording';
import { usePrinters } from '../printers/printers';
import { sourceUsed } from '../scan/choices';
import { lacksScanner } from '../scan/scanner';
import { ScannerMissing } from '../scan/ScannerMissing';
import { ScanProgress } from '../scan/ScanProgress';
import { ScanTrouble } from '../scan/ScanTrouble';
import { isScanning } from '../scan/useScanRun';
import { CopySettings } from './CopySettings';
import type { CopyDesk } from './useCopyDesk';

interface Props {
  desk: CopyDesk;
  onAddPrinter(): void;
  onOpenFile(): void;
  onHelp(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

/** Paper to paper. Nothing is kept. */
export function CopyScreen({ desk, onAddPrinter, onOpenFile, onHelp, onGuide }: Props) {
  const { t } = usePreferences();
  const { all, selected } = usePrinters();
  const { settings, scan, pages, run, warning, printing } = desk;
  const { offer, choices } = settings;
  const { document } = pages;
  const [isLeaving, setLeaving] = useState(false);
  const [isCorrecting, setCorrecting] = useState(false);
  const scanRun = scan.run;
  const isRunning = scanRun !== null && isScanning(scanRun);
  const pageCount = document?.pages.length ?? 0;

  if (!document && !isRunning && !run && (!selected || lacksScanner(selected, scan.settings))) {
    return <ScannerMissing hasPrinter={selected !== null} onAddPrinter={onAddPrinter} onOpenFile={onOpenFile} t={t} />;
  }

  if (isCorrecting && document && pageCount > 0 && !isRunning && !run) {
    return (
      <CorrectScreen
        key={document.id}
        desk={pages}
        document={document}
        title={t('copy.title')}
        back={t('correct.back.copy')}
        action={{
          text: t('copy.print'),
          icon: Printer,
          isDisabled: !choices || printing.isRunning,
          run: () => {
            setCorrecting(false);
            desk.print(false);
          },
        }}
        onBack={() => setCorrecting(false)}
        t={t}
      />
    );
  }

  const source = scan.settings.offer && scan.settings.choices ? sourceUsed(scan.settings.choices, scan.settings.offer, scan.feeder) : 'glass';
  const hasGlass = scan.settings.offer?.sources.some((each) => each.source === 'glass') ?? false;
  const isStack = source !== 'glass';
  const isPaused = !isRunning && !run && (scanRun?.problem != null || scanRun?.stage === 'stopped') && pageCount > 0;
  const failure = scan.starting.failure ?? printing.failure;
  const asking = settings.failure ?? scan.settings.failure;
  const canScan = choices !== null && scan.settings.choices !== null && !scan.isScannerTaken && !scan.starting.isRunning && !printing.isRunning;
  const pagesText = counted('print.pageCount', pageCount, t);
  const retry = () => {
    if (settings.failure) settings.retry();
    if (scan.settings.failure) scan.settings.retry();
  };

  const panel = run ? (
    <RunPanel run={run} printer={all.find(({ id }) => id === run.printerId)} onCancel={desk.cancel} onAgain={desk.again} onAnother={desk.finish} another={t('copy.another')} onHelp={onHelp} onGuide={onGuide} t={t} />
  ) : isRunning ? (
    <ScanProgress run={scanRun} pageCount={pageCount} onStop={scan.stop} t={t} />
  ) : (
    <>
      {failure && <Message tone="blocked" text={t(failure.code, failure.parameters)} />}
      {scanRun && (
        <ScanTrouble run={scanRun} pageCount={pageCount} hasGlass={hasGlass} onGuide={() => onGuide('feeder', null)} t={t}>
          {isPaused && <Button onClick={scan.dismiss}>{counted('scan.keep', pageCount, t)}</Button>}
        </ScanTrouble>
      )}
      {desk.isHeld && pageCount > 0 && <Message tone="info" text={t('copy.held')} />}
      {scan.isScannerTaken && <Message tone="info" text={t('scan.taken')} />}
      {offer && choices && scan.settings.choices ? (
        <CopySettings offer={offer} choices={choices} pageCount={pageCount} onChange={settings.change} t={t} />
      ) : asking ? (
        <Message text={t(asking.code, asking.parameters)}>
          <Button onClick={retry}>{t('print.retry')}</Button>
        </Message>
      ) : (
        <Progress text={t('print.asking')} />
      )}
      {pageCount > 0 && !isPaused && <CorrectButton disabled={printing.isRunning} onClick={() => setCorrecting(true)} t={t} />}
    </>
  );

  const startButton =
    run || isRunning ? undefined : isPaused ? (
      <Button kind="main" className="print-start" disabled={!canScan} onClick={desk.resume}>
        <Copy size={20} aria-hidden />
        {t('scan.resume')}
      </Button>
    ) : pageCount > 0 ? (
      <Button kind="main" className="print-start" disabled={!choices || printing.isRunning} onClick={() => desk.print(warning !== null)}>
        <Printer size={20} aria-hidden />
        {t(printing.isRunning ? 'print.starting' : warning ? 'print.printAnyway' : 'copy.print')}
      </Button>
    ) : (
      <Button kind="main" className="print-start" disabled={!canScan} onClick={() => desk.copy(false)}>
        <Copy size={20} aria-hidden />
        {t(scan.starting.isRunning ? 'scan.starting' : 'copy.start')}
      </Button>
    );
  const note = isPaused ? t('scan.resume.from', { number: String(pageCount + 1) }) : pageCount > 0 ? pagesText : scan.settings.offer ? t(`scan.from.${source}`) : undefined;

  return (
    <Workbench
      title={t('copy.title')}
      actions={
        document && !isRunning && !run ? (
          <button type="button" className="icon-button" aria-label={t('copy.discard')} title={t('copy.discard')} aria-disabled={scan.starting.isRunning || undefined} onClick={scan.starting.isRunning ? undefined : () => (desk.isPrinted || pageCount === 0 ? desk.finish() : setLeaving(true))}>
            <X size={18} aria-hidden />
          </button>
        ) : undefined
      }
      start={startButton}
      note={note}
      stageLabel={t('copy.pages')}
      stage={
        document && (pageCount > 0 || !isRunning) ? (
          <div className="stage-start">
            {warning && <AnswerNotices answer={warning} t={t} />}
            <PagesPane
              key={document.id}
              desk={pages}
              document={document}
              isReadOnly={isRunning || run !== null || printing.isRunning}
              onAdd={isPaused || !canScan ? undefined : () => desk.copy(true)}
              t={t}
            />
          </div>
        ) : isRunning ? (
          <StageHint icon={Copy} title={t('scan.coming')} text={t('scan.coming.text')} />
        ) : (
          <StageHint icon={Copy} title={t(isStack ? 'copy.hint.feeder' : 'copy.hint.glass')} text={t(isStack ? 'copy.hint.feeder.text' : 'copy.hint.glass.text')}>
            {isStack && (
              <Button disabled={!canScan} onClick={() => desk.copy(true)}>
                {t('copy.previewFirst')}
              </Button>
            )}
          </StageHint>
        )
      }
    >
      {panel}
      <ConfirmDialog
        isOpen={isLeaving}
        title={t('copy.discard.title')}
        text={counted('copy.discard.text', pageCount, t)}
        confirm={t('scan.discard.confirm')}
        cancel={t('scan.discard.cancel')}
        onConfirm={() => {
          setLeaving(false);
          desk.finish();
        }}
        onCancel={() => setLeaving(false)}
      />
    </Workbench>
  );
}
