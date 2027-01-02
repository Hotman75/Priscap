import type { PrinterCard } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import { CopyButton } from '../clipboard/CopyButton';
import { usePreferences } from '../preferences/preferences';
import { BuyLink } from './BuyLink';

interface Props {
  app: { name: string };
  printer: PrinterCard;
  onBack(): void;
  onBuy(): void;
}

/** The app cannot override a refusal: it says what is worth trying, and helps to ask for an exchange. */
export function CartridgeRefusedScreen({ app, printer, onBack, onBuy }: Props) {
  const { t } = usePreferences();
  const cause = printer.health.causes.find(({ kind }) => kind === 'supplyMissing');
  // The printer may say so while it still prints.
  const isPrinting = cause !== undefined && cause.severity !== 'blocking';
  // Only the model: its name and its number are nobody else's business.
  const letter = printer.model ? t('refused.letter', { model: printer.model }) : t('refused.letter.noModel');

  return (
    <Page title={t('refused.title')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      <Message tone={!cause ? 'info' : isPrinting ? 'warning' : 'blocked'} isQuiet title={t(cause ? 'refused.one' : 'refused.any')} text={t(isPrinting ? 'refused.text.printing' : cause ? 'refused.text' : 'refused.text.any', { name: app.name })} />
      <PageGroup title={t('refused.try')}>
        <Steps
          label={t('refused.try')}
          steps={[
            { title: t('refused.reseat'), note: t('refused.reseat.note') },
            { title: t('refused.reference'), note: t('refused.reference.note') },
            { title: t('refused.exchange'), note: t('refused.exchange.note') },
          ]}
        />
      </PageGroup>
      <PageGroup title={t('refused.message')}>
        <p>{letter}</p>
        <div className="page-start">
          <CopyButton kind="main" label={t('refused.copy')} text={letter} />
        </div>
      </PageGroup>
      <BuyLink printer={printer} onPress={onBuy} />
    </Page>
  );
}
