import type { PrinterCard } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import { usePreferences } from '../preferences/preferences';
import { BuyLink } from './BuyLink';
import { atStart, cartridgeToTakeOut, pairOf, theCartridge } from './cartridgeTrouble';

interface Props {
  printer: PrinterCard;
  onBack(): void;
  onBuy(): void;
}

/** Some printers go on with the cartridge that still has ink, once the other one is taken out. */
export function OneCartridgeScreen({ printer, onBack, onBuy }: Props) {
  const { t } = usePreferences();
  const pair = pairOf(printer.health);
  const out = cartridgeToTakeOut(printer.health);
  const kept = out && (out === pair!.black ? pair!.color : pair!.black);
  const outName = theCartridge(out, t);
  const keptName = theCartridge(kept, t);

  return (
    <Page title={t('oneCartridge.title')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      <Message
        tone={out ? 'warning' : 'info'}
        isQuiet
        title={out && outName ? t(out.state === 'empty' ? 'oneCartridge.empty' : 'oneCartridge.low', { cartridge: atStart(outName) }) : undefined}
        text={t('oneCartridge.some')}
      />
      <PageGroup title={t('oneCartridge.how')}>
        <Steps
          label={t('oneCartridge.how')}
          steps={[
            { title: outName ? t('oneCartridge.takeOut', { cartridge: outName }) : t('oneCartridge.takeOut.any') },
            { title: t('oneCartridge.close'), note: keptName ? t('oneCartridge.keep', { cartridge: keptName }) : undefined },
            { title: t('flagged.accept'), note: t('oneCartridge.accept.note') },
          ]}
        />
      </PageGroup>
      {out && <p className="page-note">{t(out === pair!.black ? 'oneCartridge.result.color' : 'oneCartridge.result.black')}</p>}
      <BuyLink printer={printer} onPress={onBuy} />
    </Page>
  );
}
