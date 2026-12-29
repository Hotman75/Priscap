import type { PrinterCard, PrintOffer } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { AnswerNotices } from './AnswerNotices';
import { isPhotoType, withoutColorInk } from './choices';
import { otherFailureOf } from './failures';
import type { PrintDesk } from './usePrintDesk';
import { settingNames } from './wording';

const isColorInkLow = ({ health: { causes, supplies } }: PrinterCard) =>
  causes.some(({ kind, subjects }) => (kind === 'supplyLow' || kind === 'supplyEmpty' || kind === 'supplyToConfirm') && subjects.some((place) => supplies[place]?.colors.some((color) => color !== '#000000')));

interface Props {
  desk: PrintDesk;
  printer: PrinterCard;
  t: Translate;
}

/** What is worth knowing before printing, above the preview. */
export function Notices({ desk, printer, t }: Props) {
  const { settings, preview, warning, starting } = desk;
  const { offer, choices } = settings;
  const failure = starting.failure ?? otherFailureOf(preview.failure);
  const adapted = preview.isCurrent ? (preview.preview?.adapted ?? []) : [];
  const isPhotoOnOneSide = adapted.length === 1 && adapted[0] === 'sides' && choices !== null && isPhotoType(choices.paperType);
  const plain = (each: PrintOffer) => each.paperTypes.find((type) => type === 'stationery') ?? each.defaults.paperType;
  const { document, parts } = desk.file;
  const incomplete = parts.length > 1 ? parts.find(({ isIncomplete }) => isIncomplete) : null;
  const black = offer && withoutColorInk(offer);

  return (
    <>
      {failure && <Message tone="blocked" isBanner text={t(failure.code, failure.parameters)} />}
      {warning && <AnswerNotices answer={warning} t={t} />}
      {document?.isIncomplete && <Message isBanner title={incomplete ? t('print.incomplete.oneOf', { name: incomplete.name }) : t('print.incomplete.title')} text={t('print.incomplete.text')} />}
      {isPhotoOnOneSide && offer && (
        <Message isBanner title={t('print.photoSides.title')} text={t('print.photoSides.text')}>
          <Button onClick={() => settings.change({ paperType: plain(offer) })}>{t('print.toPlain')}</Button>
        </Message>
      )}
      {adapted.length > 0 && !isPhotoOnOneSide && (
        <Message isBanner title={t('print.adapted.title')} text={t('print.adapted.text', { settings: settingNames(adapted, t) })} />
      )}
      {choices?.color === 'color' && black && isColorInkLow(printer) && (
        <Message isBanner text={t('print.colorLow')}>
          <Button onClick={() => settings.change({ color: black })}>{t('print.toBlack')}</Button>
        </Message>
      )}
    </>
  );
}
