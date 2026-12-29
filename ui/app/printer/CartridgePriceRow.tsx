import { type FormEvent, useId, useState } from 'react';
import { BridgeError, type CartridgeCost } from '../../bridge';
import { usePreferences } from '../preferences/preferences';
import { parsePrice } from '../preferences/money';
import { useFormats } from '../preferences/useFormats';
import { counted } from '../print/wording';

interface Props {
  cost: CartridgeCost;
  name: string;
  /** False when the printer does not tell how many pages it has printed. */
  countsPages: boolean;
  currency: string;
  /** Null forgets the price. */
  onPrice(amount: number | null): Promise<void>;
}

/** What was paid for a cartridge, and what a page costs with it. */
export function CartridgePriceRow({ cost: { price, pages }, name, countsPages, currency, onPrice }: Props) {
  const { t } = usePreferences();
  const { price: write, unitCost, count } = useFormats();
  const written = price ? write(price.amount, price.currency) : '';
  const [draft, setDraft] = useState<string | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const fieldId = useId();
  const noteId = useId();

  const save = () => {
    if (draft === null) return;
    const isEmpty = draft.trim() === '';
    const amount = isEmpty ? null : parsePrice(draft, currency);
    if (amount === undefined) return setFailure(t('ink.cost.invalid', { example: write(20, currency) }));
    setFailure(null);
    onPrice(amount).then(
      () => setDraft((current) => (current === draft ? null : current)),
      (error: unknown) => setFailure(t(error instanceof BridgeError ? error.code : 'error.unexpected')),
    );
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    save();
  };

  return (
    <li>
      <form className="text-field" onSubmit={submit}>
        <label htmlFor={fieldId}>{t('ink.cost.price', { name })}</label>
        <input
          id={fieldId}
          type="text"
          inputMode="decimal"
          value={draft ?? written}
          placeholder={t('ink.cost.placeholder')}
          maxLength={30}
          autoComplete="off"
          spellCheck={false}
          aria-invalid={failure !== null}
          aria-describedby={failure ? noteId : undefined}
          onChange={(event) => (setDraft(event.target.value), setFailure(null))}
          onBlur={save}
        />
      </form>
      <p className="ink-cost" role="status">
        {pages !== null && price && <b>{t('ink.cost.perPage', { cost: unitCost(price.amount / pages, price.currency) })}</b>}
        <span>{pages === null ? t(countsPages ? 'ink.cost.early' : 'ink.cost.uncounted') : counted('ink.cost.pages', pages, t, count(pages))}</span>
      </p>
      {failure && (
        <p id={noteId} role="alert" className="ink-cost-failure">
          {failure}
        </p>
      )}
    </li>
  );
}
