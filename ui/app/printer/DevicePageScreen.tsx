import { ChevronLeft } from 'lucide-react';
import type { DevicePageState, PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import './device-page.css';
import { useDevicePage } from './useDevicePage';

interface Props {
  app: { name: string };
  printer: PrinterCard;
  /** Where it leads back to, when it is not the settings. */
  backText?: string;
  onBack(): void;
}

/** The page the printer itself gives, shown by the app in a place of its own. */
export function DevicePageScreen({ app, printer, backText, onBack }: Props) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const { state, action, place, reopen, trust } = useDevicePage(bridge, printer.id);
  const { failure, isRunning } = action;
  const phase = state?.phase ?? 'opening';

  return (
    <section className="device-page" aria-labelledby="device-page-title">
      <header className="device-page-head">
        <Button kind="quiet" onClick={onBack}>
          <ChevronLeft size={18} aria-hidden />
          {backText ?? t('devicePage.back')}
        </Button>
        <div>
          <h1 id="device-page-title">{t('devicePage.title', { name: printer.name })}</h1>
          <p className="page-note">{t('devicePage.note', { name: app.name })}</p>
        </div>
        {state?.address && <p className="device-page-address">{state.address}</p>}
      </header>
      {state?.refused && <Message text={t(`devicePage.refused.${state.refused}`)} />}
      <div className="device-page-place" ref={place}>
        {failure ? (
          <Message text={t(failure.code, failure.parameters)}>
            <Button disabled={isRunning} onClick={reopen}>
              {t('devicePage.again')}
            </Button>
          </Message>
        ) : (
          <Inside phase={phase} hasNewCertificate={state?.hasNewCertificate ?? false} isBusy={isRunning} onReopen={reopen} onTrust={trust} />
        )}
      </div>
    </section>
  );
}

interface InsideProps {
  phase: DevicePageState['phase'];
  hasNewCertificate: boolean;
  isBusy: boolean;
  onReopen(): void;
  onTrust(): void;
}

/** What stands where the page goes, while it is not there. */
function Inside({ phase, hasNewCertificate, isBusy, onReopen, onTrust }: InsideProps) {
  const { t } = usePreferences();
  switch (phase) {
    case 'opening':
    case 'shown':
      return (
        <p className="device-page-waiting" role="status">
          {phase === 'opening' ? t('devicePage.opening') : ''}
        </p>
      );
    case 'unverified':
      return (
        <Message
          title={t(hasNewCertificate ? 'devicePage.changed' : 'devicePage.unverified')}
          text={t(hasNewCertificate ? 'devicePage.changed.text' : 'devicePage.unverified.text')}
        >
          <Button disabled={isBusy} onClick={onTrust}>
            {t('devicePage.trust')}
          </Button>
        </Message>
      );
    case 'noAnswer':
    case 'stopped':
      return (
        <Message title={t(`devicePage.${phase}`)} text={t(`devicePage.${phase}.text`)}>
          <Button disabled={isBusy} onClick={onReopen}>
            {t('devicePage.again')}
          </Button>
        </Message>
      );
  }
}
