import { useState } from 'react';
import type { PrinterCard } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { CopyButton } from '../clipboard/CopyButton';
import { usePreferences } from '../preferences/preferences';
import { describePrinter, lastingMessage, needsHelp } from '../printers/wording';

/** A message that the app does not know: the words of the printer, and what often helps. */
export function UnknownMessageScreen({ printer, onBack }: { printer: PrinterCard; onBack(): void }) {
  const { t } = usePreferences();
  const { health } = printer;
  const [last, setLast] = useState<string | null>(null);
  const message = lastingMessage(health, last);
  if (message !== last) setLast(message);
  const next = describePrinter(printer, t);

  return (
    <Page title={t(message ? 'message.title' : 'message.title.over')} back={{ text: t('common.back'), onPress: onBack }}>
      <div role="status">
        {message ? (
          <Message isQuiet tone="warning" title={t('message.unknown')} text={t('message.says', { message })} />
        ) : needsHelp(health) ? (
          <Message isQuiet tone="warning" title={next.title} text={next.text} />
        ) : (
          <Message isQuiet tone="ok" title={t('message.over')} />
        )}
      </div>
      {message && (
        <>
          <PageGroup title={t('message.try')}>
            <List label={t('message.try')}>
              <Row title={t('message.readScreen')} note={t('message.readScreen.note')} />
              {health.state !== 'busy' && <Row title={t('message.restart')} note={t('message.restart.note')} />}
            </List>
          </PageGroup>
          <div>
            <CopyButton label={t('message.copy')} text={message} />
          </div>
        </>
      )}
    </Page>
  );
}
