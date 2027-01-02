import type { PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { cartridgeTitle } from './costWording';
import { theCartridge } from './cartridgeTrouble';
import './refilled-screen.css';
import { RefilledCartridge } from './RefilledCartridge';
import { supplyTitles } from './supplyTitles';
import { useRefills } from './useRefills';

interface Props {
  app: { name: string };
  printer: PrinterCard;
  onBack(): void;
}

/** What may be left in a cartridge whose level the printer cannot know. */
export function RefilledScreen({ app, printer, onBack }: Props) {
  const { t } = usePreferences();
  const { guide, failure, isReading, readAgain, note, noting } = useRefills(printer.id);
  const cartridges = guide?.cartridges ?? [];
  const titles = supplyTitles(cartridges, (supply) => cartridgeTitle(supply, t));
  const unknown = cartridges.filter(({ supply, estimate }) => supply.percent === null && supply.state === 'unknown' && !estimate);
  const name = unknown.length === 1 ? theCartridge(unknown[0]!.supply, t) : undefined;
  const hasEstimate = cartridges.some(({ estimate }) => estimate);

  return (
    <Page title={t('refills.title')} back={{ text: t('printer.maintenance'), onPress: onBack }}>
      {!guide && !failure && <p role="status">{t('refills.reading')}</p>}
      {failure && (
        <Message text={t(failure.code, failure.parameters)}>
          <Button disabled={isReading} onClick={readAgain}>{t('print.retry')}</Button>
        </Message>
      )}
      {noting.failure && <Message text={t(noting.failure.code, noting.failure.parameters)} />}
      {unknown.length > 0 && (
        <Message tone="info" isQuiet title={name ? t('refills.unknown.this', { cartridge: name }) : t('refills.unknown')} text={t('refills.unknown.text')} />
      )}
      {guide && cartridges.length === 0 && <Message tone="info" title={t('refills.none')} />}
      {guide && cartridges.length > 0 && !guide.canCount && <Message tone="info" title={t('refills.uncounted')} text={t('refills.uncounted.text')}><Button disabled={isReading} onClick={readAgain}>{t('print.retry')}</Button></Message>}
      {guide &&
        cartridges
          .filter(({ estimate }) => guide.canCount || estimate)
          .map((cartridge) => (
            <RefilledCartridge
              key={cartridge.key}
              app={app}
              title={titles.get(cartridge.key)!}
              cartridge={cartridge}
              canCount={guide.canCount}
              isAlone={cartridges.length === 1}
              isBusy={noting.isRunning || isReading}
              onNote={(isRefilled) => void note(cartridge.key, isRefilled)}
            />
          ))}
      {guide?.canCount && cartridges.length > 0 && <p className="page-note">{t(hasEstimate ? 'refills.trustPaper' : 'refills.notMeasured')}</p>}
    </Page>
  );
}
