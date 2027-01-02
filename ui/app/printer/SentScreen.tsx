import { useLocale } from 'react-aria-components';
import type { PrinterCard, SentAction } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { Page } from '../../design-system/components/Page';
import type { Translate } from '../../locales/translate';
import { CopyButton } from '../clipboard/CopyButton';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { supplyName } from '../printers/wording';
import { delay, languageName } from './deviceSettingText';
import { useSent } from './useSent';

const black = '#000000';

function actionText({ kind, colors, minutes, sound, language }: SentAction, t: Translate, locale: string): string {
  if (kind === 'sleep') return t('sent.sleep', { delay: delay(minutes ?? 0, locale) });
  if (kind === 'keySound') return t('sent.keySound', { level: t(`deviceSettings.sound.${sound ?? 'off'}`) });
  if (kind === 'screenLanguage') return t('sent.screenLanguage', { language: languageName(language ?? '', locale) });
  const inks = colors.filter((color) => color !== black);
  if (colors.length === 1 && inks.length === 0) return t('sent.continue.black');
  if (inks.length > 1 && inks.length === colors.length) return t('sent.continue.color');
  return t('sent.continue.other', { name: supplyName({ name: '', kind: 'ink', colors }, t).toLowerCase() });
}

/** What the app sent to the printer to change something in it. */
export function SentScreen({ printer, onBack }: { printer: PrinterCard; onBack(): void }) {
  const { t } = usePreferences();
  const { moment } = useFormats();
  const { locale } = useLocale();
  const actions = useSent(printer.id, printer.health);
  const rows = actions.map((action) => ({ at: moment(new Date(action.at)), key: action.at, title: actionText(action, t, locale), note: t(`sent.result.${action.result}`) }));

  return (
    <Page title={t('sent.title')} back={{ text: t('common.back'), onPress: onBack }}>
      {rows.length > 0 && (
        <List label={t('sent.title')}>
          {rows.map(({ key, at, title, note }) => (
            <Row key={key} title={title} note={note}>
              <span className="row-value">{at}</span>
            </Row>
          ))}
        </List>
      )}
      <p className="page-note">{t('sent.note')}</p>
      {rows.length > 0 && (
        <div>
          <CopyButton label={t('sent.copy')} text={rows.map(({ at, title, note }) => `${at} · ${title} · ${note}`).join('\n')} />
        </div>
      )}
    </Page>
  );
}
