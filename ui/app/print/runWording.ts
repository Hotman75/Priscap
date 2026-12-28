import type { PrinterCard, PrintRun } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { blockingCause, describeCause, type Wording } from '../printers/wording';
import { counted } from './wording';

type Cause = NonNullable<PrintRun['cause']>;

/** What can hold a print for a while. The other causes are about how it ends. */
const holding: ReadonlySet<Cause> = new Set<Cause>(['waitsAtPrinter', 'held', 'printerStopped', 'waitsForTurn', 'limitReached', 'accountRefused']);

/** What makes the pages worth a look although the printer says that it is done. */
const spoiling: ReadonlySet<Cause> = new Set<Cause>(['hadProblems', 'interrupted', 'documentUnreadable', 'stoppedByPrinter', 'timedOut']);

export const isSpoiled = ({ stage, cause }: PrintRun) => stage === 'completed' && cause !== null && spoiling.has(cause);

/** What becomes of the print, and what to do. @param printer The one that prints, if it is still in the app. */
export function describeRun(run: PrintRun, printer: PrinterCard | undefined, t: Translate): Wording {
  const cause = run.cause && t(`job.${run.cause}`);
  const hold = run.cause && holding.has(run.cause) ? cause : null;
  // The printer counts sides, which are not always pages.
  const isByPage = run.pagesToPrint === run.toPrint;
  const pagesOut = run.printed > 0 ? ` ${t(isByPage ? 'print.run.pagesOut' : 'print.run.sidesOut', { count: String(run.printed) })}` : '';
  const title = t(`print.run.${run.stage}`);
  switch (run.stage) {
    case 'sending':
      return { title, text: t('print.run.keepOpen') };
    case 'waiting':
      return { title, text: hold ?? t('print.run.waiting.text') };
    case 'printing':
      return {
        title: t(isByPage ? 'print.run.progress' : 'print.run.progress.sides', { number: String(Math.min(run.printed + 1, run.toPrint)), count: String(run.toPrint) }),
        text: hold ?? t(run.isHandedOver ? 'print.run.mayClose' : 'print.run.keepOpen'),
      };
    case 'stopped': {
      // What the printer itself complains of is more precise than what it says of the document.
      const trouble = printer && blockingCause(printer.health);
      if (printer && trouble) return describeCause(trouble, printer.health, t);
      return { title, text: hold ?? t('job.printerStopped') };
    }
    case 'canceling':
      return { title, text: t('print.run.canceled.text') };
    case 'completed':
      if (isSpoiled(run)) return { title, text: t('job.hadProblems') };
      // Some printers never count.
      if (run.printed === 0) return { title, text: '' };
      if (run.printed === run.toPrint) return { title, text: `${counted('print.pageCount', run.pagesToPrint, t)}.` };
      return { title, text: `${counted(isByPage ? 'print.pageCount' : 'print.sideCount', run.printed, t)}.` };
    case 'canceled':
      return { title, text: cause ?? t('print.run.canceled.text') };
    case 'aborted':
      return { title, text: (cause ?? t('job.other')) + pagesOut };
    case 'unknown':
      return { title, text: t('print.run.unknown.text') + pagesOut };
    case 'failed':
      return { title, text: t(`printFailure.${run.failure ?? 'unexpected'}`) + pagesOut };
  }
}
