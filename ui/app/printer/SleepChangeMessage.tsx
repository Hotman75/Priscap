import { useLocale } from 'react-aria-components';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import { delay } from './deviceSettingText';
import type { SleepChange } from './useSleepChange';

interface Props extends SleepChange {
  /** What the printer offers: a delay it no longer offers cannot be put back from here. */
  choices: readonly number[];
  /** The button that was pressed goes away with the message: the keyboard goes on from the choices. */
  onPressed(): void;
}

/** What came of the last change of the delay before sleep, and how to come back from it. */
export function SleepChangeMessage({ last, isRunning, failure, change, choices, onPressed }: Props) {
  const { t } = usePreferences();
  const { locale } = useLocale();
  if (!last) return null;
  const { to, came } = last;
  const from = came?.before ?? null;
  const now = came?.now ?? null;
  const go = (minutes: number) => {
    onPressed();
    change(minutes);
  };
  const again = <Button onClick={() => go(to)}>{t('deviceSettings.again')}</Button>;
  const undo = from !== null && from !== to && choices.includes(from) && <Button onClick={() => go(from)}>{t('deviceSettings.undo')}</Button>;
  const asked = { delay: delay(to, locale) };
  const kept =
    now === null ? t('deviceSettings.sleep.refused') : now === 0 ? t('deviceSettings.sleep.keptNever') : t('deviceSettings.sleep.notTaken', { delay: delay(now, locale) });

  if (isRunning) return <p role="status">{t('deviceSettings.changing')}</p>;
  if (failure) {
    return (
      <Message title={t('deviceSettings.notSent')} text={t(failure.code, failure.parameters)}>
        {again}
      </Message>
    );
  }
  switch (came?.result) {
    case 'changed':
      return (
        <Message tone="ok" text={t('deviceSettings.sleep.changed', asked)}>
          {undo}
        </Message>
      );
    case 'changedWithOthers':
      return (
        <Message tone="warning" title={t('deviceSettings.sleep.changed', asked)} text={t('deviceSettings.others')}>
          {undo}
        </Message>
      );
    case 'notTaken':
      return (
        <Message tone="warning" title={kept} text={t('deviceSettings.notTaken')}>
          {again}
        </Message>
      );
    case 'notOffered':
      return <Message tone="warning" title={t('deviceSettings.notOffered')} text={t('deviceSettings.notOffered.text')} />;
    case 'unverified':
      return (
        <Message tone="warning" title={t('deviceSettings.unverified')} text={t('deviceSettings.unverified.text')}>
          {again}
        </Message>
      );
    default:
      return null;
  }
}
