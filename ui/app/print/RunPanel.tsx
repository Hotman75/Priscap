import type { PrinterCard, PrintRun } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { Progress } from '../../design-system/components/Progress';
import type { Translate } from '../../locales/translate';
import { type GuideKind, guideOf } from '../guides/guides';
import { usePaperBack } from '../printers/usePaperBack';
import { blockingCause } from '../printers/wording';
import { describeRun, isSpoiled } from './runWording';
import { isOver } from './usePrintRun';
import { settingNames } from './wording';

const tones: Partial<Record<PrintRun['stage'], 'ok' | 'info' | 'warning' | 'blocked'>> = {
  stopped: 'warning', completed: 'ok', canceled: 'info', aborted: 'blocked', unknown: 'warning', failed: 'blocked',
};

/** How far the bar is. Nothing while the printer alone decides. */
function advance({ stage, sent, toSend, printed, toPrint }: PrintRun): number | undefined {
  if (stage === 'sending') return sent / Math.max(toSend, 1);
  if (stage === 'printing') return printed / Math.max(toPrint, 1);
  return undefined;
}

interface Props {
  run: PrintRun;
  /** The one that prints, if it is still in the app. */
  printer: PrinterCard | undefined;
  onCancel(): void;
  /** Back to the settings of the same document. Nothing when it was closed. */
  onAgain?: () => void;
  onAnother(): void;
  /** What to do next, when it is not to print something else. */
  another?: string;
  onHelp(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
  t: Translate;
}

/** The print under way, then how it ended. */
export function RunPanel({ run, printer, onCancel, onAgain, onAnother, another, onHelp, onGuide, t }: Props) {
  const isStopped = run.stage === 'stopped';
  const paper = usePaperBack(printer, isStopped);
  const trouble = isStopped && printer ? blockingCause(printer.health) : undefined;
  const guide = trouble && guideOf(trouble);
  // The printer says it first, the print follows.
  const isGoingAgain = isStopped && paper.isGoingAgain;
  const { title, text } = isGoingAgain ? { title: t('printer.resumed'), text: '' } : describeRun(run, printer, t);
  const isFinished = isOver(run);
  const tone = isGoingAgain ? 'ok' : isSpoiled(run) ? 'warning' : tones[run.stage];

  return (
    <div className="run">
      <p className="run-printer">{t('print.run.on', { printer: run.printerName })}</p>
      {tone ? (
        <Message key={isGoingAgain ? 'goingAgain' : run.stage} tone={tone} title={title} text={text} />
      ) : (
        <>
          <Progress text={title} value={advance(run)} />
          <p>{text}</p>
        </>
      )}
      {isStopped && paper.isStillMissing && <Message title={t('printer.paperBack.notYet')} text={t('printer.paperBack.notYet.do')} />}
      {isStopped && paper.checking.failure && <Message text={t(paper.checking.failure.code, paper.checking.failure.parameters)} />}
      {run.ignored.length > 0 && <Message title={t('print.wasIgnored.title')} text={t('print.ignored.text', { settings: settingNames(run.ignored, t) })} />}
      <div className="run-actions">
        {isFinished ? (
          <>
            <Button kind="main" onClick={onAnother}>
              {another ?? t('print.run.another')}
            </Button>
            {onAgain && <Button onClick={onAgain}>{t('print.run.again')}</Button>}
            <Button kind="quiet" onClick={onHelp}>
              {t('print.run.help')}
            </Button>
          </>
        ) : (
          <>
            {isStopped && paper.isAwaited && (
              <Button kind="main" disabled={paper.checking.isRunning} onClick={paper.tell}>
                {t(paper.checking.isRunning ? 'printer.checking' : 'printer.paperBack')}
              </Button>
            )}
            {guide && printer && <Button onClick={() => onGuide(guide, printer.id)}>{t('guide.open')}</Button>}
            <Button disabled={run.stage === 'canceling'} onClick={onCancel}>
              {t('print.run.cancel')}
            </Button>
          </>
        )}
      </div>
    </div>
  );
}
