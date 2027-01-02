import { useCallback, useRef } from 'react';
import { useLocale } from 'react-aria-components';
import type { PrinterSettingClass } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Choices } from '../../design-system/components/Choices';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { delay, settingNote, settingValue } from './deviceSettingText';
import { LanguageChoice } from './LanguageChoice';
import { SettingChangeMessage } from './SettingChangeMessage';
import { useDeviceSettings } from './useDeviceSettings';
import { useSettingChange, type Came, type Wanted } from './useSettingChange';

const classes: readonly PrinterSettingClass[] = ['comfort', 'control', 'pageOnly'];

/** How the printer itself is set, as it tells it. Only the delay before sleep, the sound of the keys and the language of the screen can be changed from here, on the printers that offer it. */
export function DeviceSettings({ printerId, onUpdates }: { printerId: string; onUpdates(): void }) {
  const { t } = usePreferences();
  const { locale } = useLocale();
  const { settings, failure, readAgain, correct, refresh } = useDeviceSettings(printerId);
  const onChanged = useCallback(
    ({ kind, result, now }: Came) => {
      if (now !== null) correct(kind, kind === 'sleep' ? { minutes: now } : kind === 'keySound' ? { sound: now } : { text: now });
      // Something else is not what is shown, or may not be.
      if (result !== 'changed') refresh();
    },
    [correct, refresh],
  );
  const changing = useSettingChange(printerId, onChanged);
  const sleepChoices = useRef<HTMLDivElement>(null);
  const soundChoices = useRef<HTMLDivElement>(null);
  const languageChoices = useRef<HTMLDivElement>(null);
  const focusChoices = (kind: Wanted['kind']) =>
    ({ sleep: sleepChoices, keySound: soundChoices, screenLanguage: languageChoices })[kind].current?.querySelector<HTMLElement>('[aria-pressed="true"], select, button')?.focus();
  const startAgain = () => {
    changing.forget();
    readAgain();
  };
  // Not during a change: what would be read may already be out of date.
  const again = <Button onClick={startAgain} disabled={changing.isRunning}>{t('deviceSettings.again')}</Button>;

  if (failure || !settings || (settings.items.length === 0 && settings.isComplete)) {
    return (
      <PageGroup title={t('deviceSettings.title')}>
        {failure ? (
          <Message title={t('deviceSettings.failed')} text={t(failure.code, failure.parameters)}>
            {again}
          </Message>
        ) : (
          <p role="status">{t(settings ? 'deviceSettings.none' : 'deviceSettings.reading')}</p>
        )}
      </PageGroup>
    );
  }

  return (
    <>
      {classes.map((wanted) => {
        const items = settings.items.filter((item) => item.class === wanted);
        const title = t(`deviceSettings.${wanted}`);
        return (
          items.length > 0 && (
            <PageGroup key={wanted} title={title}>
              <List label={title}>
                {items.map((item) => {
                  const { kind, minutes, choices } = item;
                  const name = t(`deviceSettings.${kind}`);
                  if (kind === 'sleep' && minutes !== null && choices.length > 0) {
                    return (
                      <Row key={kind} title={name} note={choices.includes(minutes) ? undefined : t('deviceSettings.now', { value: settingValue(item, t, locale) })}>
                        <Choices
                          group={sleepChoices}
                          label={name}
                          value={minutes}
                          options={choices.map((choice) => ({ value: choice, text: delay(choice, locale, 'short') }))}
                          isBusy={changing.isRunning}
                          onChoose={(to) => changing.change({ kind, to })}
                        />
                      </Row>
                    );
                  }
                  if (kind === 'keySound' && item.sound && item.soundChoices.length > 0) {
                    return (
                      <Row key={kind} title={name} note={item.soundChoices.includes(item.sound) ? undefined : t('deviceSettings.now', { value: settingValue(item, t, locale) })}>
                        <Choices
                          group={soundChoices}
                          label={name}
                          value={item.sound}
                          options={item.soundChoices.map((level) => ({ value: level, text: t(`deviceSettings.sound.${level}`) }))}
                          isBusy={changing.isRunning}
                          onChoose={(to) => changing.change({ kind, to })}
                        />
                      </Row>
                    );
                  }
                  if (kind === 'screenLanguage' && item.text && item.languageChoices.length > 0) {
                    return (
                      <Row key={kind} title={name}>
                        <LanguageChoice
                          current={item.text}
                          choices={item.languageChoices}
                          isBusy={changing.isRunning}
                          group={languageChoices}
                          onChoose={(to) => changing.change({ kind, to })}
                        />
                      </Row>
                    );
                  }
                  return (
                    <Row key={kind} title={name} note={settingNote(item, t)} onPress={kind === 'automaticUpdates' ? onUpdates : undefined}>
                      <span className="row-value">{settingValue(item, t, locale)}</span>
                    </Row>
                  );
                })}
              </List>
              {wanted === 'comfort' && (
                <SettingChangeMessage {...changing} items={items} onPressed={focusChoices} />
              )}
            </PageGroup>
          )
        );
      })}
      {!settings.isComplete && (
        <Message tone="info" text={t('deviceSettings.incomplete')}>
          {again}
        </Message>
      )}
      <p className="page-note">{t('deviceSettings.note')}</p>
    </>
  );
}
