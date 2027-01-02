import { useLocale } from 'react-aria-components';
import type { PrinterSetting } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { usePreferences } from '../preferences/preferences';
import { changedText, keptText } from './settingChangeText';
import type { Came, SettingChanging, Wanted } from './useSettingChange';

interface Props extends SettingChanging {
  /** The settings as the printer tells them: a value it no longer offers cannot be put back from here. */
  items: readonly PrinterSetting[];
  /** The button that was pressed goes away with the message: the keyboard goes on from the choices. */
  onPressed(kind: Wanted['kind']): void;
}

/** What puts back the value from before, if there is one and the printer still offers it. */
function wayBack(came: Came | null, wanted: Wanted, items: readonly PrinterSetting[]): Wanted | null {
  if (!came || came.before === null || came.before === wanted.to) return null;
  const item = items.find(({ kind }) => kind === came.kind);
  if (came.kind === 'sleep') return item?.choices.includes(came.before) ? { kind: 'sleep', to: came.before } : null;
  if (came.kind === 'keySound') return item?.soundChoices.includes(came.before) ? { kind: 'keySound', to: came.before } : null;
  return item?.languageChoices.includes(came.before) ? { kind: 'screenLanguage', to: came.before } : null;
}

/** What came of the last change of a setting, and how to come back from it. */
export function SettingChangeMessage({ last, isRunning, failure, change, items, onPressed }: Props) {
  const { t } = usePreferences();
  const { locale } = useLocale();
  if (!last) return null;
  const { wanted, came } = last;
  const go = (next: Wanted) => {
    onPressed(next.kind);
    change(next);
  };
  const again = <Button onClick={() => go(wanted)}>{t('deviceSettings.again')}</Button>;
  const back = wayBack(came, wanted, items);
  const undo = back && <Button onClick={() => go(back)}>{t('deviceSettings.undo')}</Button>;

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
        <Message tone="ok" text={changedText(wanted, t, locale)}>
          {undo}
        </Message>
      );
    case 'changedWithOthers':
      return (
        <Message tone="warning" title={changedText(wanted, t, locale)} text={t(`deviceSettings.${wanted.kind}.others`)}>
          {undo}
        </Message>
      );
    case 'notTaken':
      return (
        <Message tone="warning" title={keptText(came, t, locale)} text={t('deviceSettings.notTaken')}>
          {again}
        </Message>
      );
    case 'notOffered':
      return <Message tone="warning" title={t(`deviceSettings.${wanted.kind}.notOffered`)} text={t('deviceSettings.notOffered.text')} />;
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
