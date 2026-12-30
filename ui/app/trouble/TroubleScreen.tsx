import { Copy, Wrench } from 'lucide-react';
import { useState } from 'react';
import type { PrinterCard, TroubleFinding } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { useClipboard } from '../clipboard/useClipboard';
import { type GuideKind, guideOf } from '../guides/guides';
import { usePreferences } from '../preferences/preferences';
import { blockingCause } from '../printers/wording';
import { StepList } from './StepList';
import './trouble-screen.css';
import { steps, useTroubleshooting } from './useTroubleshooting';
import { describeFinding, describeSettled, repairable, summarize } from './wording';

interface Props {
  app: { name: string; version: string };
  printer: PrinterCard;
  onBack(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

/** Nothing prints any more: the app looks for the cause, and repairs what it can once the user agrees. */
export function TroubleScreen({ app, printer, onBack, onGuide }: Props) {
  const { t } = usePreferences();
  const trouble = useTroubleshooting(printer);
  const { findings, at, failure, cause, settled, isOver, isRepairing, problem } = trouble;
  const back = { text: t('common.back'), onPress: onBack };

  const undo = trouble.canUndo && (
    <Button disabled={isRepairing} onClick={trouble.undo}>
      {t('trouble.undo')}
    </Button>
  );

  if (settled)
    return (
      <Page title={t('trouble.fixed')} back={back}>
        <Message tone="ok" {...describeSettled(settled, t)} />
        {problem && <Message title={t(`trouble.repair.${problem === 'refused' ? 'refused' : 'failed'}`)} text={t(`trouble.repair.${problem === 'refused' ? 'refused' : 'failed'}.do`)} />}
        <div className="trouble-actions">
          <Button kind="main" onClick={onBack}>
            {t('trouble.finish')}
          </Button>
          {undo}
        </div>
      </Page>
    );

  return (
    <Page title={t('printer.troubleshooting')} intro={t('trouble.intro')} back={back}>
      <StepList findings={findings} at={at} />
      {at && !isRepairing && (
        <div className="trouble-actions">
          <Button onClick={onBack}>{t('trouble.stop')}</Button>
        </div>
      )}
      {cause && <Cause key={`${cause.cause}${cause.document?.number}`} finding={cause} printer={printer} onGuide={onGuide} trouble={trouble} />}
      {failure && (
        <>
          <Message text={t(failure.code, failure.parameters)} />
          <div className="trouble-actions">
            <Button kind="main" onClick={trouble.look}>
              {t('trouble.again')}
            </Button>
          </div>
        </>
      )}
      {isOver && (
        <>
          <Message tone="info" title={t(steps.some((step) => findings[step]?.outcome === 'skipped') ? 'trouble.nothing.partial' : 'trouble.nothing')} text={t('trouble.nothing.do')} />
          {undo && <div className="trouble-actions">{undo}</div>}
          <CopySummary text={summarize(app, printer, findings, t)} />
        </>
      )}
    </Page>
  );
}

interface CauseProps {
  finding: TroubleFinding;
  printer: PrinterCard;
  trouble: ReturnType<typeof useTroubleshooting>;
  onGuide: Props['onGuide'];
}

function Cause({ finding, printer, trouble, onGuide }: CauseProps) {
  const { t } = usePreferences();
  const [isQueueShown, setQueueShown] = useState(false);
  const { problem, isRepairing } = trouble;
  // Once refused, asking the same again would change nothing: the search starts over.
  const canRepair = !problem && finding.cause !== null && repairable.has(finding.cause);
  const blocking = finding.cause === 'printerMessage' ? blockingCause(printer.health) : undefined;
  const guide = blocking && guideOf(blocking);
  const others = finding.others ?? [];
  const failed = problem === 'refused' ? 'refused' : 'failed';

  return (
    <>
      {problem ? <Message key="problem" tone="blocked" title={t(`trouble.repair.${failed}`)} text={t(`trouble.repair.${failed}.do`)} /> : <Message {...describeFinding(finding, printer, t)} />}
      <div className="trouble-actions">
        {canRepair && (
          <Button kind="main" disabled={isRepairing} onClick={trouble.repair}>
            <Wrench size={18} aria-hidden />
            {t(isRepairing ? 'trouble.repairing' : 'trouble.repair')}
          </Button>
        )}
        {guide && (
          <Button kind="main" onClick={() => onGuide(guide, printer.id)}>
            {t('guide.open')}
          </Button>
        )}
        {!canRepair && (
          <Button kind={guide ? 'plain' : 'main'} onClick={trouble.look}>
            {t('trouble.again')}
          </Button>
        )}
        {(finding.document || others.length > 0) && (
          <Button aria-expanded={isQueueShown} onClick={() => setQueueShown(!isQueueShown)}>
            {t(isQueueShown ? 'trouble.queue.hide' : 'trouble.queue.show')}
          </Button>
        )}
      </div>
      {isQueueShown && (
        <List label={t('trouble.queue')}>
          {finding.document && <Row title={finding.document.name || t('trouble.unnamed')} note={t('trouble.queue.blocked')} />}
          {others.map((name, place) => (
            <Row key={place} title={name || t('trouble.unnamed')} note={t('trouble.queue.waiting')} />
          ))}
        </List>
      )}
    </>
  );
}

function CopySummary({ text }: { text: string }) {
  const { t } = usePreferences();
  const { state, put } = useClipboard();
  return (
    <>
      <div className="trouble-actions">
        <Button kind="main" onClick={() => void put(text)}>
          <Copy size={18} aria-hidden />
          {t(state === 'done' ? 'common.copied' : 'trouble.copy')}
        </Button>
      </div>
      <pre className="trouble-summary">{text}</pre>
      <p className={state === 'failed' ? 'page-note' : 'for-screen-readers'} role="status">
        {state === 'done' ? t('common.copied') : state === 'failed' ? t('common.copyFailed') : ''}
      </p>
    </>
  );
}
