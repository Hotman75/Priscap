import { Printer } from 'lucide-react';
import type { PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import type { GuideKind } from '../guides/guides';
import { AnswerNotices } from '../print/AnswerNotices';
import { RunPanel } from '../print/RunPanel';
import type { TestPage } from './useTestPage';

interface Props {
  printer: PrinterCard;
  page: TestPage;
  /** Another button of the screen is the one to press. */
  isSecondary?: boolean;
  /** The page is out: to say what it looks like. */
  onPrinted(): void;
  onHelp(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
  t: Translate;
}

/** The button of the test page, then the page on its way. */
export function TestPagePanel({ printer, page, isSecondary = false, onPrinted, onHelp, onGuide, t }: Props) {
  const { run, answer, printing } = page;
  const isOut = run?.stage === 'completed';
  const failure = printing.failure && <Message text={t(printing.failure.code, printing.failure.parameters)} />;
  if (run) {
    return (
      <>
        <RunPanel
          run={run}
          printer={printer}
          onCancel={page.cancel}
          onAnother={() => {
            page.dismiss();
            if (isOut) onPrinted();
          }}
          another={t(isOut ? 'testPage.printed' : 'testPage.close')}
          onHelp={onHelp}
          onGuide={onGuide}
          t={t}
        />
        {failure}
      </>
    );
  }
  return (
    <div className="test-page-start">
      {answer && <AnswerNotices answer={answer} t={t} />}
      {failure}
      <Button kind={isSecondary ? undefined : 'main'} className="page-start" disabled={printing.isRunning} onClick={() => page.print(answer !== null)}>
        <Printer size={18} aria-hidden />
        {t(printing.isRunning ? 'print.starting' : answer ? 'print.printAnyway' : 'testPage.print')}
      </Button>
      <p className="page-note">{t(printer.hasInk === false ? 'testPage.cost.toner' : 'testPage.cost')}</p>
    </div>
  );
}
