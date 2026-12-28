import { FolderOpen, Printer, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Button } from '../../design-system/components/Button';
import { EmptyState } from '../../design-system/components/EmptyState';
import { Message } from '../../design-system/components/Message';
import { Progress } from '../../design-system/components/Progress';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import '../../design-system/components/icon-button.css';
import { MoreSettings } from './MoreSettings';
import { Notices } from './Notices';
import { OpeningScreen } from './OpeningScreen';
import { PreviewPane } from './PreviewPane';
import './print-screen.css';
import { RunPanel } from './RunPanel';
import { SettingsPanel } from './SettingsPanel';
import type { PrintDesk } from './usePrintDesk';
import { counted } from './wording';

interface Props {
  desk: PrintDesk;
  onAddPrinter(): void;
  onHelp(): void;
}

export function PrintScreen({ desk, onAddPrinter, onHelp }: Props) {
  const { t } = usePreferences();
  const { all, selected } = usePrinters();
  const [isMoreOpen, setMoreOpen] = useState(false);
  const panel = useRef<HTMLElement>(null);
  const { file, settings, preview, warning, starting, run, isPrinted } = desk;
  const { offer, choices } = settings;
  const { document } = file;
  const isEditing = document !== null && run === null;
  // While it prints, the document that prints: another one may have been opened since.
  const shown = !run || isPrinted ? document : null;
  const next = file.locked?.name ?? (shown ? undefined : document?.name);

  useEffect(() => {
    if (!isEditing) setMoreOpen(false);
  }, [isEditing]);

  // A locked file is asked about even above an open one.
  if (!run && (file.locked || !document)) return <OpeningScreen file={file} t={t} />;
  if (!selected && !run) {
    return (
      <EmptyState icon={Printer} title={t('print.noPrinter.title')} text={t('print.noPrinter.text')}>
        <Button kind="main" onClick={onAddPrinter}>
          {t('device.add')}
        </Button>
      </EmptyState>
    );
  }

  const closeMore = () => {
    setMoreOpen(false);
    panel.current?.querySelector<HTMLElement>('.print-more')?.focus();
  };
  const printAnother = () => {
    desk.dismiss();
    if (shown && !file.locked) file.close();
  };
  const name = run?.documentName ?? document?.name;
  const made = preview.preview;
  const sheetCount = made && choices ? made.sheets.length * choices.copies : 0;

  return (
    <div className="print">
      <aside ref={panel} className="print-panel">
        <header>
          <h1 title={name}>{name}</h1>
          {isEditing && (
            <button type="button" className="icon-button" aria-label={t('print.changeFile')} title={t('print.changeFile')} onClick={file.choose}>
              <FolderOpen size={18} aria-hidden />
            </button>
          )}
          {shown && !file.locked && (
            <button type="button" className="icon-button" aria-label={t('print.closeFile')} title={t('print.closeFile')} onClick={file.close}>
              <X size={18} aria-hidden />
            </button>
          )}
        </header>
        <div className="print-panel-body">
          {file.opening.failure && <Message text={t(file.opening.failure.code, file.opening.failure.parameters)} />}
          {file.isOnlyFirst && <Message tone="info" text={t('print.onlyFirst')} />}
          {run && next && <Message tone="info" text={t('print.nextFile', { name: next })} />}
          {run ? (
            <RunPanel
              run={run}
              printer={all.find(({ id }) => id === run.printerId)}
              onCancel={desk.cancel}
              onAgain={shown ? desk.dismiss : undefined}
              onAnother={printAnother}
              onHelp={onHelp}
              t={t}
            />
          ) : offer && choices ? (
            <SettingsPanel desk={desk} offer={offer} choices={choices} isMoreOpen={isMoreOpen} onToggleMore={() => (isMoreOpen ? closeMore() : setMoreOpen(true))} t={t} />
          ) : settings.failure ? (
            <Message text={t(settings.failure.code, settings.failure.parameters)}>
              <Button onClick={settings.retry}>{t('print.retry')}</Button>
            </Message>
          ) : (
            <Progress text={t('print.asking')} />
          )}
        </div>
        {isEditing && choices && (
          <footer>
            <Button
              kind="main"
              className="print-start"
              disabled={!preview.isCurrent || starting.isRunning}
              onClick={() => desk.start(warning !== null)}
            >
              <Printer size={20} aria-hidden />
              {t(starting.isRunning ? 'print.starting' : warning ? 'print.printAnyway' : 'print.start')}
            </Button>
            {made && (
              <p>
                {counted('print.pageCount', made.pageCount * choices.copies, t)}, {counted('print.sheetCount', sheetCount, t)}
              </p>
            )}
          </footer>
        )}
      </aside>
      <section className="print-stage" aria-label={t('print.preview')}>
        {isEditing && selected && <Notices desk={desk} printer={selected} t={t} />}
        <div className="print-stage-body">
          {shown && made ? (
            <PreviewPane key={shown.id} preview={made} isCurrent={preview.isCurrent} t={t} />
          ) : (
            shown && choices && !preview.failure && (
              <div className="print-stage-wait">
                <Progress text={t('print.preview.making')} />
              </div>
            )
          )}
          {isMoreOpen && isEditing && offer && choices && <MoreSettings desk={desk} offer={offer} choices={choices} onClose={closeMore} t={t} />}
        </div>
      </section>
    </div>
  );
}
