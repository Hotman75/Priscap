import type { UpdateProblem } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import type { Updates } from './useUpdates';
import './update-banner.css';

interface Props {
  updates: Updates;
  name: string;
  /** Of the app that is running. */
  version: string;
  onOpen(): void;
}

/** Where the update of the app stands, over every screen. Nothing most of the time. */
export function UpdateBanner({ updates, name, version, onOpen }: Props) {
  const { t } = usePreferences();
  const { state } = updates;
  if (!state) return null;

  const { stage, offer, problem } = state;
  if (offer && stage === 'downloading') {
    const title = t('updates.downloading', { name, version: offer.version });
    return (
      <Message tone="info" isBanner title={title} text={t('updates.downloading.text')}>
        <progress className="update-progress" aria-label={title} value={offer.size > 0 ? Math.min(state.received / offer.size, 1) : undefined} />
        <Button onClick={updates.cancel}>{t('updates.cancel')}</Button>
      </Message>
    );
  }
  if (offer && stage === 'waiting') {
    return (
      <Message tone="info" isBanner title={t('updates.waiting', { name, version: offer.version })} text={t('updates.waiting.text')}>
        <Button onClick={updates.cancel}>{t('updates.cancel')}</Button>
      </Message>
    );
  }
  if (offer && stage === 'installing') return <Message tone="info" isBanner text={t('updates.installing', { name })} />;

  // A check that failed is told in the settings, where it was asked for.
  if (problem && problem !== 'checkFailed') {
    return (
      <Message isBanner title={t('updates.failed')} text={t(reasons[problem])}>
        {offer && <Button onClick={updates.install}>{t('updates.retry')}</Button>}
        <Button kind="quiet" onClick={updates.dismiss}>
          {t(offer ? 'updates.later' : 'common.gotIt')}
        </Button>
      </Message>
    );
  }
  if (state.isJustInstalled) {
    return (
      <Message tone="ok" isBanner title={t('updates.done', { name, version })}>
        <Button onClick={updates.dismiss}>{t('common.gotIt')}</Button>
      </Message>
    );
  }
  if (state.isAnnounced && offer) {
    return (
      <Message tone="info" isBanner title={t('updates.available', { name })}>
        <Button onClick={onOpen}>{t('updates.see')}</Button>
        <Button kind="quiet" onClick={updates.postpone}>
          {t('updates.later')}
        </Button>
      </Message>
    );
  }
  return null;
}

const reasons = {
  downloadFailed: 'updates.downloadFailed',
  untrusted: 'updates.untrusted',
  installFailed: 'updates.installFailed',
} as const satisfies Record<Exclude<UpdateProblem, 'checkFailed'>, string>;
