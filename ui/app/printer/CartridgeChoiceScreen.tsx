import { useState } from 'react';
import type { PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { ConfirmDialog } from '../../design-system/components/ConfirmDialog';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { BeforeAnotherBrand } from './BeforeAnotherBrand';
import { useDeviceSettings } from './useDeviceSettings';

interface Props {
  app: { name: string };
  printer: PrinterCard;
  backText: string;
  onBack(): void;
  /** The page of the printer: its updates are only changed there. */
  onOpenPage(): void;
}

/** What the updates of a printer mean for cartridges of other brands. */
export function CartridgeChoiceScreen({ app, printer, backText, onBack, onOpenPage }: Props) {
  const { t } = usePreferences();
  const { settings, failure, readAgain } = useDeviceSettings(printer.id);
  const [isStopping, setStopping] = useState(false);
  const updatesItself = settings?.items.find((item) => item.kind === 'automaticUpdates')?.isOn ?? null;
  const again = <Button onClick={readAgain}>{t('deviceSettings.again')}</Button>;
  const openPage = (
    <Button kind="main" className="page-start" onClick={onOpenPage}>
      {t('cartridgeChoice.openPage')}
    </Button>
  );
  const elsewhere = (
    <>
      {openPage}
      <p className="page-note">{t('cartridgeChoice.untold.note')}</p>
    </>
  );

  return (
    <Page title={t('cartridgeChoice.title')} back={{ text: backText, onPress: onBack }}>
      {!settings && !failure && <p role="status">{t('deviceSettings.reading')}</p>}
      {failure && (
        <Message title={t('deviceSettings.failed')} text={t(failure.code, failure.parameters)}>
          {again}
        </Message>
      )}
      {failure && elsewhere}
      {settings && updatesItself === true && (
        <>
          <Message tone="info" title={t('cartridgeChoice.on')} text={t('cartridgeChoice.on.text')} />
          <PageGroup title={t('cartridgeChoice.yours')}>
            <List label={t('cartridgeChoice.yours')}>
              <Row title={t('cartridgeChoice.keep')} note={t('cartridgeChoice.keep.note')}>
                <span className="row-value">{t('cartridgeChoice.current')}</span>
              </Row>
              <Row title={t('cartridgeChoice.stop')} note={t('cartridgeChoice.stop.note')} onPress={() => setStopping(true)} />
            </List>
          </PageGroup>
        </>
      )}
      {settings && updatesItself === false && (
        <>
          <Message tone="ok" title={t('cartridgeChoice.off')} text={t('cartridgeChoice.off.text')} />
          <p>{t('cartridgeChoice.resume')}</p>
          {openPage}
        </>
      )}
      {settings && updatesItself === null && (
        <>
          <Message tone="info" title={t(settings.isComplete ? 'cartridgeChoice.untold' : 'cartridgeChoice.unread')} text={t('cartridgeChoice.untold.text')}>
            {!settings.isComplete && again}
          </Message>
          {elsewhere}
        </>
      )}
      <BeforeAnotherBrand appName={app.name} />
      <ConfirmDialog
        isOpen={isStopping}
        title={t('cartridgeChoice.ask')}
        text={t('cartridgeChoice.ask.text')}
        confirm={t('cartridgeChoice.openPage')}
        cancel={t('cartridgeChoice.ask.no')}
        onConfirm={onOpenPage}
        onCancel={() => setStopping(false)}
      >
        <p>{t('cartridgeChoice.ask.price')}</p>
        <p>{t('cartridgeChoice.ask.how')}</p>
      </ConfirmDialog>
    </Page>
  );
}
