import { useEffect, useId, useRef, useState } from 'react';
import type { CartridgeStay } from '../../bridge';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { counted } from '../print/wording';
import { StayPriceForm } from './StayPriceForm';

interface Props {
  stay: CartridgeStay;
  /** Of the title that names the cartridge. */
  titleId: string;
  /** Of the whole log, for a price that is still to be given. */
  currency: string;
  /** Null forgets the price. */
  onPrice(amount: number | null): Promise<void>;
}

/** One cartridge: when it was in the printer, what it printed, and what it cost. */
export function CartridgeStayRow({ stay, titleId, currency, onPrice }: Props) {
  const { since, until, isFirst, pages, isAtLeast, isUnsure, price, isPriceCarried, pageCost } = stay;
  const { t } = usePreferences();
  const { dayOfYear, count, price: write, pageCost: writeCost } = useFormats();
  const [isEditing, setIsEditing] = useState(false);
  const link = useRef<HTMLButtonElement>(null);
  const wasEditing = useRef(false);
  const periodId = useId();
  const describedBy = `${titleId} ${periodId}`;

  // The field goes away with the keyboard focus: it returns where it came from.
  useEffect(() => {
    if (wasEditing.current && !isEditing) link.current?.focus();
    wasEditing.current = isEditing;
  }, [isEditing]);

  const from = dayOfYear(new Date(since));
  const to = until === null ? '' : dayOfYear(new Date(until));
  const period =
    until === null
      ? t(isFirst ? 'cartridges.inPlace' : 'cartridges.since', { day: from })
      : t(isFirst ? 'cartridges.until' : 'cartridges.between', { day: to, from, to });
  const isThere = isFirst && t(until === null ? 'cartridges.thereSince' : 'cartridges.there', { day: from });

  // A price that was given for another cartridge is not said to be what this one cost.
  const paid = price ? t(isPriceCarried ? 'cartridges.price.carried' : 'cartridges.price', { price: write(price.amount, price.currency) }) : t('cartridges.noPrice');

  return (
    <li className="cartridge-stay">
      <p>
        <b id={periodId}>{period}</b>
        <small>{isThere || paid}</small>
        {isUnsure && <small>{t('cartridges.unsure')}</small>}
      </p>
      <div className="cartridge-stay-use">
        {pages !== null && (
          <p>
            <b>{counted(isAtLeast ? 'cartridges.atLeast' : 'print.pageCount', pages, t, count(pages))}</b>
            {until === null && !isFirst && <small>{t('cartridges.soFar')}</small>}
            {pageCost !== null && <small>{t('cost.aPage', { cost: writeCost(pageCost, price?.currency ?? currency) })}</small>}
          </p>
        )}
        {!isFirst && !isEditing && (
          <button ref={link} type="button" className="cartridge-stay-price" aria-describedby={describedBy} onClick={() => setIsEditing(true)}>
            {t(price ? 'cartridges.price.edit' : 'cartridges.price.add')}
          </button>
        )}
      </div>
      {isEditing && <StayPriceForm price={price} isCarried={isPriceCarried} currency={currency} describedBy={describedBy} onPrice={onPrice} onClose={() => setIsEditing(false)} />}
    </li>
  );
}
