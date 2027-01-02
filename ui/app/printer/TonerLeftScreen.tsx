import type { PrinterCard } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import { usePreferences } from '../preferences/preferences';
import { supplyNames } from '../printers/wording';
import { BuyLink } from './BuyLink';
import { endingToners } from './cartridgeTrouble';

interface Props {
  printer: PrinterCard;
  onBack(): void;
  onBuy(): void;
}

/** A setting of some laser printers, to use up what is left of a toner. */
export function TonerLeftScreen({ printer, onBack, onBuy }: Props) {
  const { t } = usePreferences();
  const toners = endingToners(printer.health);
  const empty = toners.filter(({ state }) => state === 'empty');
  const names = supplyNames(empty.length > 0 ? empty : toners, t);
  // The only maker whose manual describes it.
  const isBrother = /^brother\b/i.test(printer.model ?? '');

  return (
    <Page title={t('tonerLeft.title')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      <Message
        tone={names ? 'warning' : 'info'}
        isQuiet
        title={names ? t(empty.length > 0 ? 'tonerLeft.empty' : 'tonerLeft.low', { names }) : undefined}
        text={t(isBrother ? 'tonerLeft.brother' : 'tonerLeft.some')}
      />
      <PageGroup title={t('tonerLeft.screen')}>
        <Steps
          label={t('tonerLeft.screen')}
          steps={[
            { title: t('tonerLeft.open') },
            { title: t(isBrother ? 'tonerLeft.find.brother' : 'tonerLeft.find'), note: t('tonerLeft.find.note') },
            { title: t(isBrother ? 'tonerLeft.choose' : 'tonerLeft.choose.some') },
          ]}
        />
      </PageGroup>
      <p className="page-note">{t(isBrother ? 'tonerLeft.quality.brother' : 'tonerLeft.quality')}</p>
      <BuyLink printer={printer} onPress={onBuy} />
    </Page>
  );
}
