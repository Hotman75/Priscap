import { FolderOpen, Wifi } from 'lucide-react';
import type { PhoneState } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import { PhoneCode } from './PhoneCode';
import type { Phone } from './usePhone';

interface Props {
  state: PhoneState;
  phone: Phone;
  onChooseFile(): void;
}

/** The code to read, or why there is none and what to do. */
export function PhoneEntrance({ state, phone, onChooseFile }: Props) {
  const { t } = usePreferences();
  const { network, code } = state;
  const hasFiles = state.files.length > 0;
  const chooseFile = (
    <Button onClick={onChooseFile}>
      <FolderOpen size={18} aria-hidden />
      {t('print.choose')}
    </Button>
  );

  switch (state.stage) {
    case 'ready':
      return (
        <div className={hasFiles ? 'phone-card phone-card-small' : 'phone-card'}>
          {code && <PhoneCode code={code} label={t('phone.code')} />}
          <div className="phone-card-text">
            <h2>{t(hasFiles ? 'phone.more' : 'phone.scan')}</h2>
            <p>{t(hasFiles ? 'phone.more.text' : 'phone.scan.text')}</p>
            {!hasFiles && (
              <p className="phone-network">
                <Wifi size={18} aria-hidden />
                <span>{t('phone.sameNetwork', { network })}</span>
              </p>
            )}
          </div>
        </div>
      );
    case 'publicNetwork':
      return (
        <>
          <Message title={t('phone.public')} text={t('phone.public.text', { network })}>
            <Button kind={hasFiles ? 'plain' : 'main'} onClick={phone.openNetworkSettings}>
              <Wifi size={18} aria-hidden />
              {t('phone.settings')}
            </Button>
          </Message>
          <Message tone="info" isQuiet title={t('phone.away')} text={t('phone.away.text')}>
            {chooseFile}
          </Message>
        </>
      );
    case 'noNetwork':
      return <Message title={t('phone.offline')} text={t('phone.offline.text')} />;
    case 'blocked':
      return (
        <Message title={t('phone.blocked')} text={t('phone.blocked.text')}>
          {chooseFile}
        </Message>
      );
    case 'expired':
      return (
        <Message tone="info" title={t('phone.expired')} text={t('phone.expired.text')}>
          <Button kind={hasFiles ? 'plain' : 'main'} disabled={phone.action.isRunning} onClick={phone.renew}>
            {t('phone.again')}
          </Button>
        </Message>
      );
    default:
      return null;
  }
}
