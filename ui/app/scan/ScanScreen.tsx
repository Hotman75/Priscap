import { Save, ScanLine, X } from 'lucide-react';
import { useEffect, useState } from 'react';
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
import type { PagesDesk } from '../pages/usePagesDesk';
import type { Saving } from '../pages/useSaving';
import { Workbench } from '../pages/Workbench';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { counted } from '../print/wording';
import { usePrinters } from '../printers/printers';
import { sourceToResume, sourceUsed } from './choices';
import { formatName } from './formatName';
import { SavedPanel } from './SavedPanel';
import { SavePanel } from './SavePanel';
import { lacksScanner } from './scanner';
import { ScannerMissing } from './ScannerMissing';
import { ScanProgress } from './ScanProgress';
import { ScanSettings } from './ScanSettings';
import { ScanTrouble } from './ScanTrouble';
import { UnfinishedScans } from './UnfinishedScans';
import type { ScanDesk } from './useScanDesk';
import { isScanning } from './useScanRun';
import type { Unfinished } from './useUnfinished';

interface Props {
  scan: ScanDesk;
  pages: PagesDesk;
  saving: Saving;
  unfinished: Unfinished;
  onPrint(): void;
  onAddPrinter(): void;
  onOpenFile(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

/** Paper to a file: the settings, the pages as they come, then the file. */
export function ScanScreen({ scan, pages, saving, unfinished, onPrint, onAddPrinter, onOpenFile, onGuide }: Props) {
  const { t } = usePreferences();
  const formats = useFormats();
  const { selected } = usePrinters();
  const [isAdding, setAdding] = useState(false);
  const [isLeaving, setLeaving] = useState(false);
  const [isCorrecting, setCorrecting] = useState(false);
  const { run, settings, starting } = scan;
  const { offer, choices } = settings;
  const { document } = pages;
  const isRunning = run !== null && isScanning(run);
  const pageCount = document?.pages.length ?? 0;

  // The settings have done their part once the pages come.
  useEffect(() => {
    if (isRunning || !document) setAdding(false);
  }, [isRunning, document]);

  if (!document && !isRunning && (!selected || lacksScanner(selected, settings))) {
    return <ScannerMissing hasPrinter={selected !== null} onAddPrinter={onAddPrinter} onOpenFile={onOpenFile} t={t} />;
  }

  const canSave = pageCount > 0 && !saving.saving.isRunning && saving.choices.name.trim() !== '';
  const saveText = saving.saving.isRunning ? t('save.running') : t('save.start', { format: formatName(saving.choices.format, t) });

  if (isCorrecting && document && pageCount > 0 && !isRunning && !saving.saved) {
    return (
      <CorrectScreen
        key={document.id}
        desk={pages}
        document={document}
        title={saving.choices.name.trim() || document.name}
        back={t('correct.back.scan')}
        action={{
          text: saveText,
          icon: Save,
          isDisabled: !canSave,
          run: () => {
            setCorrecting(false);
            saving.save();
          },
        }}
        onBack={() => setCorrecting(false)}
        t={t}
      />
    );
  }

  const source = offer && choices ? sourceUsed(choices, offer, scan.feeder) : 'glass';
  const hasGlass = offer?.sources.some((each) => each.source === 'glass') ?? false;
  const start = (part?: Parameters<ScanDesk['start']>[1]) => void scan.start(document?.name ?? t('scan.documentName', { date: formats.day(new Date()) }), part);
  const leave = () => {
    setLeaving(false);
    scan.dismiss();
    void pages.close();
  };
  const showFeeder = () => onGuide('feeder', null);
  const askToLeave = () => (document?.isSaved || pageCount === 0 ? leave() : setLeaving(true));

  const hint = source === 'glass' ? 'glass' : scan.feeder === 'loaded' ? 'ready' : 'feeder';
  const isPaused = !isRunning && !isAdding && run?.problem != null && pageCount > 0;
  const isSettingUp = !isRunning && !isPaused && (isAdding || !document);
  const { saved } = saving;

  const panel = isRunning ? (
    <ScanProgress run={run} pageCount={pageCount} onStop={scan.stop} t={t} />
  ) : isPaused ? (
    <>
      {starting.failure && <Message tone="blocked" text={t(starting.failure.code, starting.failure.parameters)} />}
      <ScanTrouble run={run} pageCount={pageCount} hasGlass={hasGlass} onGuide={showFeeder} t={t}>
        <Button onClick={scan.dismiss}>{counted('scan.keep', pageCount, t)}</Button>
      </ScanTrouble>
    </>
  ) : isSettingUp ? (
    <>
      {starting.failure && <Message tone="blocked" text={t(starting.failure.code, starting.failure.parameters)} />}
      {run && <ScanTrouble run={run} pageCount={0} hasGlass={hasGlass} onGuide={showFeeder} t={t} />}
      {scan.isScannerTaken && <Message tone="info" text={t('scan.taken')} />}
      {offer && choices ? (
        <ScanSettings offer={offer} choices={choices} source={source} onChange={settings.change} t={t} />
      ) : settings.failure ? (
        <Message text={t(settings.failure.code, settings.failure.parameters)}>
          <Button onClick={settings.retry}>{t('print.retry')}</Button>
        </Message>
      ) : (
        selected && <Progress text={t('scan.asking')} />
      )}
      {isAdding && (
        <Button kind="quiet" className="print-more" onClick={() => setAdding(false)}>
          {t('scan.add.cancel')}
        </Button>
      )}
    </>
  ) : saved ? (
    <SavedPanel saving={saving} saved={saved} size={formats.size} onPrint={onPrint} onAnother={leave} t={t} />
  ) : (
    document && (
      <>
        <SavePanel saving={saving} document={document} size={formats.size} t={t} />
        <CorrectButton disabled={pageCount === 0} onClick={() => setCorrecting(true)} t={t} />
        <Button kind="quiet" className="print-more" disabled={pageCount === 0} onClick={onPrint}>
          {t('scan.print')}
        </Button>
      </>
    )
  );

  const canScan = choices !== null && !scan.isScannerTaken && !starting.isRunning;
  const startButton = isRunning ? undefined : isPaused ? (
    <Button kind="main" className="print-start" disabled={!canScan} onClick={() => start({ source: sourceToResume(run, selected?.id ?? null) })}>
      <ScanLine size={20} aria-hidden />
      {t('scan.resume')}
    </Button>
  ) : isSettingUp ? (
    <Button kind="main" className="print-start" disabled={!canScan} onClick={() => start()}>
      <ScanLine size={20} aria-hidden />
      {t(starting.isRunning ? 'scan.starting' : isAdding ? 'pages.add' : 'scan.start')}
    </Button>
  ) : saved ? undefined : (
    <Button kind="main" className="print-start" disabled={!canSave} onClick={saving.save}>
      <Save size={20} aria-hidden />
      {saveText}
    </Button>
  );
  const pagesText = counted('print.pageCount', pageCount, t);
  const note = isPaused
    ? t('scan.resume.from', { number: String(pageCount + 1) })
    : isSettingUp
      ? offer
        ? t(`scan.from.${source}`)
        : undefined
      : saving.measure
        ? t('save.summary', { pages: pagesText, size: formats.size(saving.measure.bytes) })
        : pagesText;
  const title = isRunning ? 'scan.title.running' : isPaused ? 'scan.title.paused' : isSettingUp ? (isAdding ? 'pages.add' : 'scan.title') : 'save.title';

  return (
    <Workbench
      title={saved && !isRunning && !isAdding ? saved.name : t(title)}
      actions={
        document && !isRunning && !isAdding && !saved ? (
          <button type="button" className="icon-button" aria-label={t('scan.discard')} title={t('scan.discard')} aria-disabled={scan.starting.isRunning || undefined} onClick={scan.starting.isRunning ? undefined : askToLeave}>
            <X size={18} aria-hidden />
          </button>
        ) : undefined
      }
      start={startButton}
      note={note}
      stageLabel={t('scan.pages')}
      stage={
        document && (pageCount > 0 || !isRunning) ? (
          <PagesPane key={document.id} desk={pages} document={document} isReadOnly={isRunning} onAdd={isAdding || isPaused ? undefined : () => setAdding(true)} t={t} />
        ) : isRunning ? (
          <StageHint icon={ScanLine} title={t('scan.coming')} text={t('scan.coming.text')} />
        ) : (
          <div className="stage-start">
            <UnfinishedScans unfinished={unfinished} t={t} />
            <StageHint icon={ScanLine} title={t(`scan.hint.${hint}`)} text={t(`scan.hint.${hint}.text`)} />
          </div>
        )
      }
    >
      {panel}
      <ConfirmDialog
        isOpen={isLeaving}
        title={t('scan.discard.title')}
        text={counted('scan.discard.text', pageCount, t)}
        confirm={t('scan.discard.confirm')}
        cancel={t('scan.discard.cancel')}
        onConfirm={leave}
        onCancel={() => setLeaving(false)}
      />
    </Workbench>
  );
}
