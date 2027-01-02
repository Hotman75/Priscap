import { useEffect, useRef, useState } from 'react';
import type { PrinterCard } from '../../bridge';
import { ConfirmDialog } from '../../design-system/components/ConfirmDialog';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import type { TextKey } from '../../locales/translate';
import type { GuideKind } from '../guides/guides';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { type AdviceKind, advices } from './advice';
import { AdviceView } from './AdviceView';
import { AlignView } from './AlignView';
import { CleanedView } from './CleanedView';
import { CleaningView } from './CleaningView';
import { CompareView } from './CompareView';
import { printsColor } from './printsColor';
import { RestView } from './RestView';
import { StartView } from './StartView';
import { TestPagePanel } from './TestPagePanel';
import { useTestPage } from './useTestPage';
import { useUpkeep } from './useUpkeep';
import './wrong-pages.css';

type View = 'start' | 'compare' | 'whole' | 'cleaning' | 'cleaned' | 'rest' | 'align' | AdviceKind;

const titles = {
  start: 'wrongPages.title', compare: 'compare.title', whole: 'compare.whole', cleaning: 'cleaning.title', cleaned: 'cleaned.title', rest: 'rest.title', align: 'align.title',
} as const satisfies Partial<Record<View, TextKey>>;

interface Props {
  app: { name: string };
  printer: PrinterCard;
  onBack(): void;
  onHelp(): void;
  onGuide(kind: GuideKind, printerId: string | null): void;
}

/** From a page that comes out wrong to what helps, without cleaning for nothing. */
export function WrongPagesScreen({ app, printer, onBack, onHelp, onGuide }: Props) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [view, setView] = useState<View>('start');
  const [isAsking, setAsking] = useState(false);
  /** The levels are read before a cleaning: a printer that sleeps takes its time. */
  const [isChecking, setChecking] = useState(false);
  const upkeep = useUpkeep(bridge, printer.id);
  const page = useTestPage(bridge, printer.id, t);
  const top = useRef<HTMLDivElement>(null);
  const { state, changing } = upkeep;
  const { forget } = changing;

  const shown = useRef(view);
  useEffect(() => {
    if (shown.current === view) return;
    shown.current = view;
    forget();
    top.current?.scrollIntoView({ block: 'start' });
  }, [view, forget]);

  const clean = async () => {
    if (changing.isRunning) return;
    const from = shown.current;
    const known = await upkeep.know();
    if (!known || shown.current !== from) return;
    if (known.isCleaning) setView('cleaning');
    else if (known.shouldWait) setView('rest');
    else setAsking(true);
  };
  /** Goes on once it is done, unless the user went elsewhere meanwhile. */
  const follow = async (work: () => Promise<boolean>, next: View) => {
    const from = shown.current;
    if ((await work()) && shown.current === from) setView(next);
  };
  const begin = async () => {
    setAsking(false);
    setChecking(true);
    await follow(upkeep.begin, 'cleaning');
    setChecking(false);
  };
  const testPage = (isSecondary = false) => (
    <TestPagePanel
      printer={printer}
      page={page}
      isSecondary={isSecondary}
      // The three drawings are about print heads: a laser has none.
      onPrinted={() => setView(printer.hasInk === false ? 'start' : 'compare')}
      onHelp={onHelp}
      onGuide={onGuide}
      t={t}
    />
  );

  const content = () => {
    switch (view) {
      case 'start':
        return <StartView hasInk={printer.hasInk} isCleaning={state?.isCleaning ?? false} testPage={testPage()} onClean={clean} onSteps={() => setView('cleaning')} onAlign={() => setView('align')} onAdvice={setView} t={t} />;
      case 'compare':
        return <CompareView hasColor={printsColor(printer.health.supplies)} onWhole={() => setView('whole')} onMissing={clean} onShifted={() => setView('align')} t={t} />;
      case 'whole':
        return <Message tone="ok" isQuiet title={t('whole.title')} text={t('whole.text')} />;
      case 'cleaning':
        return (
          <CleaningView
            isRunning={changing.isRunning}
            onDone={() => follow(upkeep.end, 'cleaned')}
            onAbandon={() => follow(upkeep.abandon, 'start')}
            t={t}
          />
        );
      case 'cleaned':
        return <CleanedView levels={upkeep.used ?? []} testPage={testPage()} t={t} />;
      case 'rest':
        return <RestView isReminded={state?.remindAt != null} isRunning={changing.isRunning} onRemind={upkeep.remind} onClean={() => setAsking(true)} t={t} />;
      case 'align':
        return <AlignView testPage={testPage()} t={t} />;
      default:
        return <AdviceView kind={view} testPage={testPage(true)} t={t} />;
    }
  };

  const isStart = view === 'start';
  return (
    <div ref={top}>
      <Page
        title={t(view in titles ? titles[view as keyof typeof titles] : advices[view as AdviceKind].title)}
        intro={view === 'compare' ? t('compare.question') : undefined}
        back={{ text: t(isStart ? 'printer.maintenance' : 'wrongPages.title'), onPress: isStart ? onBack : () => setView('start') }}
      >
        {changing.failure && <Message text={t(changing.failure.code, changing.failure.parameters)} />}
        {isChecking && view !== 'cleaning' && <Message tone="info" isQuiet text={t('printer.checking')} />}
        {content()}
      </Page>
      <ConfirmDialog isOpen={isAsking} title={t('clean.ask')} text={t('clean.ask.text')} confirm={t('clean.confirm')} cancel={t('clean.cancel')} onConfirm={begin} onCancel={() => setAsking(false)}>
        <p>{t('clean.ask.cost', { name: app.name })}</p>
      </ConfirmDialog>
    </div>
  );
}
