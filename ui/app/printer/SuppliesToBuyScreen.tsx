import { useState } from 'react';
import type { PrinterCard, ReferenceNoted } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { Page, PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { usePrinters } from '../printers/printers';
import { supplyName } from '../printers/wording';
import { cartridgeTitle } from './costWording';
import { MakerSiteLink } from './MakerSiteLink';
import { ReferenceList } from './ReferenceList';
import { ReferencesForm } from './ReferencesForm';
import { supplyTitles } from './supplyTitles';
import { useBuyingGuide } from './useBuyingGuide';

interface Props {
  app: { name: string };
  printer: PrinterCard;
  backText: string;
  onBack(): void;
  onOtherBrand(): void;
}

/** Which cartridges to ask for: what the printer says, otherwise what the user read on them. Never a guess. */
export function SuppliesToBuyScreen({ app, printer, backText, onBack, onOtherBrand }: Props) {
  const { t } = usePreferences();
  const { dayOfYear } = useFormats();
  const { bridge } = usePrinters();
  const { guide, failure, isReading, readAgain, noteNow } = useBuyingGuide(printer.id);
  const [isChanging, setChanging] = useState(false);
  const isToner = printer.hasInk === false;

  const all = guide ? [...guide.cartridges, ...guide.drums] : [];
  const isListed = ({ reference, isSubscribed }: (typeof all)[number]) => reference !== null || isSubscribed;
  const missing = all.filter((choice) => !isListed(choice));
  const noted = all.filter(({ notedAt }) => notedAt !== null);
  const isTold = all.some(({ reference, notedAt }) => reference !== null && notedAt === null);
  // In the order of the printer, whatever is changed.
  const toWrite = all.filter((choice) => !isListed(choice) || (isChanging && choice.notedAt !== null));
  const names = supplyTitles(all, (supply) => supplyName(supply, t));
  const titles = supplyTitles(all, (supply) => cartridgeTitle(supply, t));
  const cartridges = guide?.cartridges.filter(isListed) ?? [];
  const drums = guide?.drums.filter(isListed) ?? [];
  const again = <Button disabled={isReading} onClick={readAgain}>{t('print.retry')}</Button>;
  const asked = t(isToner ? 'buying.ask.toner' : 'buying.ask');

  const save = async (references: ReferenceNoted[]) => {
    await bridge.call('printers.noteReferences', { id: printer.id, references });
    noteNow(references);
    setChanging(false);
    readAgain();
  };

  return (
    <Page title={t(isToner ? 'buying.title.toner' : 'buying.title')} back={{ text: backText, onPress: onBack }}>
      {!guide && !failure && <p role="status">{t('buying.reading')}</p>}
      {failure && <Message text={t(failure.code, failure.parameters)}>{again}</Message>}
      {guide && !guide.hasAnswered && (missing.length > 0 || all.length === 0) && (
        <Message title={t('buying.unread')} text={t('buying.silent.text')}>{again}</Message>
      )}
      {guide?.hasAnswered && (missing.length > 0 || all.length === 0) && (
        <Message tone="info" title={t(cartridges.length + drums.length > 0 ? 'buying.silent.some' : 'buying.silent')} text={t('buying.silent.text')}>
          {all.length === 0 && again}
        </Message>
      )}
      {cartridges.length > 0 && (
        <PageGroup title={asked}>
          <ReferenceList label={asked} choices={cartridges} titles={names} />
        </PageGroup>
      )}
      {drums.length > 0 && (
        <PageGroup title={t('buying.drum')}>
          <ReferenceList label={t('buying.drum')} choices={drums} titles={names} />
        </PageGroup>
      )}
      {isTold && <p className="page-note">{t('buying.told')}</p>}
      {noted.length > 0 && !isChanging && (
        <div>
          <p className="page-note">{t('buying.noted', { day: dayOfYear(new Date(Math.max(...noted.map(({ notedAt }) => notedAt!)))) })}</p>
          <Button kind="quiet" onClick={() => setChanging(true)}>{t('buying.change')}</Button>
        </div>
      )}
      {toWrite.length > 0 && (
        <PageGroup title={t('buying.note')}>
          <ReferencesForm choices={toWrite} titles={titles} onSave={save} onCancel={isChanging ? () => setChanging(false) : undefined} />
        </PageGroup>
      )}
      {guide?.site && (missing.length > 0 || all.length === 0) && <MakerSiteLink printerId={printer.id} site={guide.site} />}
      <List>
        <Row title={t('buying.other')} note={t('buying.other.note')} onPress={onOtherBrand} />
      </List>
      <p className="page-note">{t('buying.free', { name: app.name })}</p>
    </Page>
  );
}
