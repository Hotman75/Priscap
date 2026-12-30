import type { PrinterCard, TroubleCause, TroubleFinding, TroubleStep } from '../../bridge';
import type { Translate } from '../../locales/translate';
import { blockingCause, describeCause, describePrinter, type Wording } from '../printers/wording';
import { type Findings, steps } from './useTroubleshooting';

export const repairable: ReadonlySet<TroubleCause> = new Set(['queuePaused', 'markedOffline', 'documentBlocked']);

export type StepState = 'done' | 'cause' | 'running' | 'waiting' | 'skipped';

export function stateOf(step: TroubleStep, at: TroubleStep | null, finding: TroubleFinding | undefined): StepState {
  if (step === at) return 'running';
  if (!finding) return 'waiting';
  return finding.outcome === 'fine' ? 'done' : finding.outcome;
}

export function describeStep(step: TroubleStep, state: StepState, finding: TroubleFinding | undefined, t: Translate): { title: string; note?: string } {
  if (state === 'cause' && finding?.cause) return { title: t(`trouble.found.${finding.cause}`) };
  if (state === 'running' && step === 'printer') return { title: t('trouble.step.printer.running') };
  if (state === 'skipped' && step !== 'network' && step !== 'printer') {
    if (finding?.note === 'stillWaiting') return { title: t('trouble.stillWaiting'), note: t('trouble.stillWaiting.do') };
    // The reason is the same for the queue and for Windows: told once.
    const note = step !== 'windows' && finding?.note && finding.note !== 'addressChanged' ? t(`trouble.note.${finding.note}`) : undefined;
    return { title: t(`trouble.skipped.${step}`), note };
  }
  return { title: t(`trouble.step.${step}`), note: state === 'done' && finding?.note === 'addressChanged' ? t('trouble.note.addressChanged') : undefined };
}

const counted = (count: number) => (count === 1 ? 'one' : 'other');

/** What stands in the way, and what to do or what the repair will do. */
export function describeFinding({ cause, document, others, queue }: TroubleFinding, printer: PrinterCard, t: Translate): Wording {
  if (cause === 'printerMessage') {
    const blocking = blockingCause(printer.health);
    return blocking ? describeCause(blocking, printer.health, t) : describePrinter(printer, t);
  }
  const title = t(`trouble.${cause!}`);
  const count = others?.length ?? 0;
  const waiting = count > 0 ? ` ${t(`trouble.${cause === 'documentBlocked' ? 'thenPrints' : 'thenPrintsAll'}.${counted(count)}`, { count: String(count) })}` : '';
  if (cause === 'documentBlocked') {
    const deletes = document?.name ? t('trouble.documentBlocked.do', { document: document.name, queue: queue ?? '' }) : t('trouble.documentBlocked.unnamed', { queue: queue ?? '' });
    return { title: count > 0 ? title : t('trouble.documentBlocked.alone'), text: `${deletes}${waiting}` };
  }
  const text = t(`trouble.${cause!}.do`, { queue: queue ?? '' });
  return { title, text: cause && repairable.has(cause) ? `${text}${waiting}` : text };
}

/** @param isPartial something could not be checked: nothing is promised about it. */
export function describeSettled({ cause, others }: TroubleFinding, isPartial: boolean, t: Translate): { title: string; text?: string } {
  if (!cause || !repairable.has(cause)) return { title: t(isPartial ? 'trouble.nothing.partial' : 'trouble.settled') };
  const count = others?.length ?? 0;
  return {
    title: t(cause === 'markedOffline' ? 'trouble.settled.markedOffline' : 'trouble.settled.queue'),
    text: count > 0 ? t(`trouble.printing.${counted(count)}`, { count: String(count) }) : undefined,
  };
}

/** For somebody who helps. Only the model and what was checked: no name, address, serial number or document. */
export function summarize(app: { name: string; version: string }, { model }: PrinterCard, findings: Findings, t: Translate): string {
  const lines = steps.map((step) => {
    const { title, note } = describeStep(step, stateOf(step, null, findings[step]), findings[step], t);
    return `- ${title}${note ? ` (${note})` : ''}`;
  });
  return [`${app.name} ${app.version}`, ...(model ? [model] : []), ...lines].join('\n');
}
