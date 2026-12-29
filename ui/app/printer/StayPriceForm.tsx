import { type FormEvent, useId, useState } from 'react';
import { BridgeError, type CartridgePrice } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { parsePrice } from '../preferences/money';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';

interface Props {
  price: CartridgePrice | null;
  /** Given for another cartridge: saved as it is, it becomes the price of this one. */
  isCarried: boolean;
  currency: string;
  describedBy: string;
  /** Null forgets the price. */
  onPrice(amount: number | null): Promise<void>;
  onClose(): void;
}

/** What was paid for a cartridge of the log. Left empty, the price is forgotten. */
export function StayPriceForm({ price, isCarried, currency, describedBy, onPrice, onClose }: Props) {
  const { t } = usePreferences();
  const { price: write } = useFormats();
  const written = price ? write(price.amount, price.currency) : '';
  const [draft, setDraft] = useState(written);
  const [failure, setFailure] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const fieldId = useId();
  const failureId = useId();

  const save = (event: FormEvent) => {
    event.preventDefault();
    if (isSaving) return;
    // What was not touched stays as it is, in its own currency.
    const isSame = draft === written;
    if (isSame && !(isCarried && price?.currency === currency)) return onClose();
    const amount = isSame ? price!.amount : draft.trim() === '' ? null : parsePrice(draft, currency);
    if (amount === undefined) return setFailure(t('ink.cost.invalid', { example: write(20, currency) }));
    setIsSaving(true);
    onPrice(amount).then(onClose, (error: unknown) => {
      setIsSaving(false);
      setFailure(t(error instanceof BridgeError ? error.code : 'error.unexpected'));
    });
  };

  // Once sent, it can no longer be given up: closing would hide what comes of it.
  const cancel = () => isSaving || onClose();

  return (
    <form className="text-field cartridge-stay-form" onSubmit={save} onKeyDown={(event) => event.key === 'Escape' && (event.stopPropagation(), cancel())}>
      <label htmlFor={fieldId}>{t('cartridges.price.label')}</label>
      <div>
        <input
          id={fieldId}
          type="text"
          inputMode="decimal"
          value={draft}
          placeholder={t('ink.cost.placeholder')}
          maxLength={30}
          autoComplete="off"
          autoFocus
          spellCheck={false}
          aria-invalid={failure !== null}
          aria-describedby={failure ? `${describedBy} ${failureId}` : describedBy}
          onChange={(event) => (setDraft(event.target.value), setFailure(null))}
        />
        <Button type="submit" disabled={isSaving}>{t('cartridges.price.save')}</Button>
        <Button kind="quiet" disabled={isSaving} onClick={cancel}>{t('cartridges.price.cancel')}</Button>
      </div>
      {failure && (
        <p id={failureId} role="alert" className="ink-cost-failure">
          {failure}
        </p>
      )}
    </form>
  );
}
