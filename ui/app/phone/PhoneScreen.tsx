import { LoaderCircle, Printer } from 'lucide-react';
import type { Bridge } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { counted } from '../print/wording';
import { PhoneEntrance } from './PhoneEntrance';
import './phone-screen.css';
import { ReceivedFiles } from './ReceivedFiles';
import { useArrival } from './useArrival';
import { usePhone } from './usePhone';

interface Props {
  bridge: Bridge;
  backText: string;
  onBack(): void;
  /** Takes what was received to the print screen, where nothing prints by itself. */
  onPrepare(): void;
  onChooseFile(): void;
}

/** Receives files from a phone on the same network. */
export function PhoneScreen({ bridge, backText, onBack, onPrepare, onChooseFile }: Props) {
  const { t } = usePreferences();
  const phone = usePhone(bridge);
  const { state, action } = phone;
  const files = state?.files ?? [];
  const isArriving = useArrival(state?.arriving ?? 0);
  const received = counted('phone.received', files.length, t);
  const isStarting = !action.failure && (!state || state.stage === 'starting' || state.stage === 'off');

  return (
    <Page title={t('phone.title')} back={{ text: backText, onPress: onBack }}>
      {action.failure && <Message text={t(action.failure.code, action.failure.parameters)} />}
      {files.length === 0 && state && <PhoneEntrance state={state} phone={phone} onChooseFile={onChooseFile} />}
      <div className="phone-news" role="status">
        {files.length > 0 ? (
          <>
            <h2>{received}</h2>
            {isArriving && (
              <p>
                <LoaderCircle size={18} aria-hidden />
                {t('phone.arriving')}
              </p>
            )}
          </>
        ) : (
          (isStarting || state?.stage === 'ready') && (
            <p>
              <LoaderCircle size={18} aria-hidden />
              {t(isStarting ? 'phone.starting' : isArriving ? 'phone.arriving' : 'phone.waiting')}
            </p>
          )
        )}
      </div>
      {files.length > 0 && (
        <>
          <ReceivedFiles files={files} label={received} onRemove={phone.remove} />
          <Button kind="main" className="page-start" disabled={isArriving} onClick={onPrepare}>
            <Printer size={18} aria-hidden />
            {counted('phone.prepare', files.length, t)}
          </Button>
          {state && <PhoneEntrance state={state} phone={phone} onChooseFile={onChooseFile} />}
        </>
      )}
      {files.length === 0 && state?.stage === 'ready' && <Message tone="info" isQuiet title={t('phone.promise')} text={t('phone.promise.text')} />}
    </Page>
  );
}
