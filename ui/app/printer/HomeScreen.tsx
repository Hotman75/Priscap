import { Copy, Droplet, History, Printer, ScanLine, Settings2, Smartphone, Wrench } from 'lucide-react';
import { useState } from 'react';
import type { HealthCause, PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { type GuideKind, guideOf } from '../guides/guides';
import type { Section } from '../navigation/sections';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { useAction } from '../printers/useAction';
import { usePaperBack } from '../printers/usePaperBack';
import { blockingCause, describePrinter, mainCause, needsHelp, otherNotes, unknownMessage } from '../printers/wording';
import '../../design-system/components/page.css';
import './home-screen.css';
import { TestPageReminder } from '../upkeep/TestPageReminder';
import { pageFor } from './cartridgeTrouble';
import { EndingRefills } from './EndingRefills';
import type { PrinterPage } from './pages';
import { PrinterPicture } from './PrinterPicture';
import { SupplyLevels } from './SupplyLevels';
import { useSent } from './useSent';

const tones = { blocking: 'blocked', attention: 'warning', information: 'info' } as const;

interface Props {
  printer: PrinterCard;
  /** It has just gone on printing, at the end of a guide. */
  isGoingAgain: boolean;
  onNavigate(section: Section): void;
  onOpen(page: PrinterPage): void;
  onPhone(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

export function HomeScreen({ printer, isGoingAgain, onNavigate, onOpen, onPhone, onGuide }: Props) {
  const { t } = usePreferences();
  const { bridge, hasMoved, dismissMoved, isRead, markRead } = usePrinters();
  const checking = useAction();
  const resuming = useAction();
  const paper = usePaperBack(printer);
  const [resumed, setResumed] = useState(isGoingAgain ? printer.id : null);
  const { health, abilities } = printer;
  const hasSent = useSent(printer.id, health, resuming.isRunning).length > 0;
  const canContinue = blockingCause(health)?.canContinue === true;
  const main = mainCause(health);
  const mainGuide = main && guideOf(main);
  const showHow = (cause: HealthCause | undefined, about: string) => {
    const guide = cause && guideOf(cause);
    const page = cause && pageFor(cause, printer);
    if (!guide && !page) return undefined;
    return <Button aria-description={about} onClick={() => (guide ? onGuide(guide, printer.id) : onOpen(page!))}>{t('guide.open')}</Button>;
  };
  // It stopped again: the next good news will be another one.
  if (resumed === printer.id && !resuming.isRunning && needsHelp(health)) setResumed(null);
  // It goes on after all, perhaps from its own screen: what failed before no longer matters.
  if (resuming.failure && (health.state === 'ready' || health.state === 'busy')) resuming.forget();
  const goOn = async () => {
    if (await resuming.run(() => bridge.call('printers.continue', { id: printer.id }))) setResumed(printer.id);
  };
  const { title, text } = describePrinter(printer, t);
  const notes = otherNotes(health, t).filter(({ cause }) => cause.severity === 'blocking' || !isRead(cause));
  // As long as the printer has not said what it can do, nothing is hidden.
  const can = (ability: PrinterCard['abilities'][number]) => abilities.length === 0 || abilities.includes(ability);

  return (
    <>
      {hasMoved && (
        <Message tone="ok" isBanner title={t('printer.movedTitle', { name: printer.name })}>
          <Button onClick={dismissMoved}>{t('common.gotIt')}</Button>
        </Message>
      )}
      {resumed === printer.id && !needsHelp(health) && (
        <Message tone="ok" isBanner title={t('printer.resumed')}>
          <Button onClick={() => setResumed(null)}>{t('common.gotIt')}</Button>
        </Message>
      )}
      {paper.isGoingAgain && (
        <Message tone="ok" isBanner title={t('printer.resumed')}>
          <Button onClick={paper.dismiss}>{t('common.gotIt')}</Button>
        </Message>
      )}
      {paper.isStillMissing && <Message isBanner title={t('printer.paperBack.notYet')} text={t('printer.paperBack.notYet.do')} />}
      {paper.checking.failure && <Message isBanner text={t(paper.checking.failure.code, paper.checking.failure.parameters)} />}
      {checking.failure && <Message isBanner text={t(checking.failure.code, checking.failure.parameters)} />}
      {resuming.failure && <Message isBanner text={t(resuming.failure.code, resuming.failure.parameters)} />}
      {notes.map(({ cause, title, text }) => (
        <Message key={title} tone={tones[cause.severity]} isBanner title={title} text={text}>
          {(!mainGuide || guideOf(cause) !== mainGuide) && showHow(cause, title)}
          {cause.severity !== 'blocking' && <Button onClick={() => markRead(cause)}>{t('common.gotIt')}</Button>}
        </Message>
      ))}
      <EndingRefills key={printer.id} printer={printer} onOpen={() => onOpen('cartridge-refilled')} />
      <TestPageReminder key={`test page ${printer.id}`} printerId={printer.id} onOpen={() => onOpen('wrong-pages')} />
      {printer.pause && !printer.pause.isRead && (
        <Message isBanner tone="info" title={t('printer.pauseTitle', { days: `${printer.pause.days}` })} text={t('printer.pause.do')}>
          <Button onClick={() => checking.run(() => bridge.call('printers.markPauseRead', { id: printer.id }))}>{t('common.gotIt')}</Button>
        </Message>
      )}
      <div className="home">
        <section className="home-printer">
          <PrinterPicture url={printer.pictureUrl} />
          <div role="status">
            <h1>{title}</h1>
            <p>{text}</p>
          </div>
          {canContinue && (
            <Button kind="main" disabled={resuming.isRunning} onClick={goOn}>
              {t(resuming.isRunning ? 'printer.continuing' : 'printer.continue')}
            </Button>
          )}
          {paper.isAwaited && (
            <Button kind="main" disabled={paper.checking.isRunning} onClick={paper.tell}>
              {t(paper.checking.isRunning ? 'printer.checking' : 'printer.paperBack')}
            </Button>
          )}
          {needsHelp(health) && !canContinue && !paper.isAwaited && (
            <Button
              kind="main"
              disabled={checking.isRunning}
              onClick={() => checking.run(() => bridge.call('printers.refresh', { id: printer.id }))}
            >
              {t(checking.isRunning ? 'printer.checking' : 'printer.checkAgain')}
            </Button>
          )}
          {showHow(main, title)}
          {unknownMessage(health) && <Button onClick={() => onOpen('message')}>{t('message.open')}</Button>}
          {health.state !== 'unreachable' && <SupplyLevels supplies={health.supplies} />}
        </section>
        <div className="home-actions">
          <section className="home-tasks" aria-label={t('printer.do')}>
            <button type="button" className="task task-main" onClick={() => onNavigate('print')}>
              <Printer size={30} strokeWidth={1.5} aria-hidden />
              <span>
                <b>{t('nav.print')}</b>
                <small>{t('printer.print.note')}</small>
              </span>
            </button>
            {can('scan') && (
              <button type="button" className="task" onClick={() => onNavigate('scan')}>
                <ScanLine size={24} strokeWidth={1.5} aria-hidden />
                <span>
                  <b>{t('nav.scan')}</b>
                  <small>{t('printer.scan.note')}</small>
                </span>
              </button>
            )}
            {can('scan') && can('print') && (
              <button type="button" className="task" onClick={() => onNavigate('copy')}>
                <Copy size={24} strokeWidth={1.5} aria-hidden />
                <span>
                  <b>{t('nav.copy')}</b>
                  <small>{t(can('feeder') ? 'printer.copy.note' : 'printer.copyGlass.note')}</small>
                </span>
              </button>
            )}
          </section>
          <section className="page-group">
            <h2>{t('printer.this')}</h2>
            <List label={t('printer.this')}>
              <Row icon={Settings2} title={t('printer.settings')} onPress={() => onOpen('settings')} />
              <Row icon={Droplet} title={t('printer.maintenance')} onPress={() => onOpen('maintenance')} />
              <Row icon={Wrench} title={t('printer.troubleshooting')} onPress={() => onOpen('troubleshooting')} />
              <Row icon={Smartphone} title={t('printer.phone')} onPress={onPhone} />
              {hasSent && <Row icon={History} title={t('sent.title')} onPress={() => onOpen('sent')} />}
            </List>
          </section>
        </div>
      </div>
    </>
  );
}
