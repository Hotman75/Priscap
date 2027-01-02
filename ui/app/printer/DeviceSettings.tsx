import { useLocale } from 'react-aria-components';
import type { PrinterSettingClass } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { settingNote, settingValue } from './deviceSettingText';
import { useDeviceSettings } from './useDeviceSettings';

const classes: readonly PrinterSettingClass[] = ['comfort', 'control', 'pageOnly'];

/** How the printer itself is set, as it tells it. Nothing is changed from here. */
export function DeviceSettings({ printerId, onUpdates }: { printerId: string; onUpdates(): void }) {
  const { t } = usePreferences();
  const { locale } = useLocale();
  const { settings, failure, readAgain } = useDeviceSettings(printerId);
  const again = <Button onClick={readAgain}>{t('deviceSettings.again')}</Button>;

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
                {items.map((item) => (
                  <Row key={item.kind} title={t(`deviceSettings.${item.kind}`)} note={settingNote(item, t)} onPress={item.kind === 'automaticUpdates' ? onUpdates : undefined}>
                    <span className="row-value">{settingValue(item, t, locale)}</span>
                  </Row>
                ))}
              </List>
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
