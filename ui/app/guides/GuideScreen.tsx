import { useEffect, useRef } from 'react';
import type { PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { describePrinter } from '../printers/wording';
import './guide-screen.css';
import { type GuideKind, guides, stillThere } from './guides';
import { useGuideCheck } from './useGuideCheck';

interface Props {
  kind: GuideKind;
  /** The one that complains, when it can say whether the moves were enough. */
  printer: PrinterCard | undefined;
  backText: string;
  onBack(): void;
  /** The user made the moves, and the printer no longer complains. */
  onSettled(): void;
  onHelp(): void;
}

/** What to do with one's hands, in three drawings, then the printer is asked whether all is well. */
export function GuideScreen({ kind, printer, backText, onBack, onSettled, onHelp }: Props) {
  const { t } = usePreferences();
  const { title, caution, steps, done } = guides[kind];
  const { checking, left, isUnheard, tell } = useGuideCheck(kind, printer, onSettled);
  const toldKeys = left && stillThere(kind, left);
  const still = toldKeys ? { title: t(toldKeys.title), text: t(toldKeys.text) } : isUnheard && printer ? describePrinter(printer, t) : undefined;
  const actions = useRef<HTMLDivElement>(null);

  // A message has just pushed the buttons down, perhaps out of a small window.
  const isTelling = still !== undefined || checking.failure !== null;
  useEffect(() => {
    if (isTelling) actions.current?.scrollIntoView({ block: 'nearest' });
  }, [isTelling]);

  return (
    <Page isWide title={t(title)} back={{ text: backText, onPress: onBack }}>
      {caution && <Message isQuiet title={t(caution.title)} text={t(caution.text)} />}
      <ol className="guide-steps">
        {steps.map(({ Drawing, title, text }) => (
          <li key={title} className="guide-step">
            <div className="guide-drawing">
              <Drawing />
            </div>
            <div className="guide-text">
              <b>{t(title)}</b>
              <p>{t(text)}</p>
            </div>
          </li>
        ))}
      </ol>
      <p className="page-note">{t('guide.mayDiffer')}</p>
      {still && <Message title={still.title} text={still.text} />}
      {checking.failure && <Message text={t(checking.failure.code, checking.failure.parameters)} />}
      <div className="guide-actions" ref={actions}>
        <Button kind="main" disabled={checking.isRunning} onClick={tell}>
          {t(checking.isRunning ? 'printer.checking' : done)}
        </Button>
        <Button onClick={onHelp}>{t('guide.notEnough')}</Button>
      </div>
    </Page>
  );
}
