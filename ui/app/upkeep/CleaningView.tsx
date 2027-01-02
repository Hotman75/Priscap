import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import type { Translate } from '../../locales/translate';

interface Props {
  isRunning: boolean;
  onDone(): void;
  onAbandon(): void;
  t: Translate;
}

/** The cleaning is started on the printer: no standard lets the app ask for it. */
export function CleaningView({ isRunning, onDone, onAbandon, t }: Props) {
  return (
    <>
      <Message tone="info" isQuiet title={t('onPrinter.title')} text={t('onPrinter.text')} />
      <PageGroup title={t('onPrinter.screen')}>
        <Steps
          label={t('onPrinter.screen')}
          steps={[
            { title: t('cleaning.ready') },
            { title: t('onPrinter.menu'), note: t('onPrinter.menu.note') },
            { title: t('cleaning.choose'), note: t('cleaning.choose.note') },
            { title: t('cleaning.wait'), note: t('cleaning.wait.note') },
          ]}
        />
      </PageGroup>
      <div className="upkeep-actions">
        <Button kind="main" disabled={isRunning} onClick={onDone}>
          {t(isRunning ? 'printer.checking' : 'cleaning.done')}
        </Button>
        <Button kind="quiet" disabled={isRunning} onClick={onAbandon}>
          {t('cleaning.abandon')}
        </Button>
      </div>
    </>
  );
}
