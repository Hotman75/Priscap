import { type FormEvent, useId, useState } from 'react';
import { BridgeError } from '../../bridge';
import { usePreferences } from '../preferences/preferences';

interface Props {
  label: string;
  /** What is kept, written for the field. Empty when nothing was typed yet. */
  written: string;
  /** @returns undefined for what cannot be understood. */
  read(text: string): number | undefined;
  /** Says what to type instead. */
  invalid: string;
  isWhole?: boolean;
  /** Null forgets the value. */
  onSave(value: number | null): Promise<void>;
}

/** One value of an offer, kept as soon as the field is left. */
export function OfferField({ label, written, read, invalid, isWhole = false, onSave }: Props) {
  const { t } = usePreferences();
  const [draft, setDraft] = useState<string | null>(null);
  const [failure, setFailure] = useState<string | null>(null);
  const fieldId = useId();
  const failureId = useId();

  const save = () => {
    if (draft === null) return;
    if (draft === written) return setDraft(null);
    const value = draft.trim() === '' ? null : read(draft);
    if (value === undefined) return setFailure(invalid);
    setFailure(null);
    onSave(value).then(
      () => setDraft((current) => (current === draft ? null : current)),
      (error: unknown) => setFailure(t(error instanceof BridgeError ? error.code : 'error.unexpected')),
    );
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    save();
  };

  return (
    <form className="text-field" onSubmit={submit}>
      <label htmlFor={fieldId}>{label}</label>
      <input
        id={fieldId}
        type="text"
        inputMode={isWhole ? 'numeric' : 'decimal'}
        value={draft ?? written}
        maxLength={30}
        autoComplete="off"
        spellCheck={false}
        aria-invalid={failure !== null}
        aria-describedby={failure ? failureId : undefined}
        onChange={(event) => (setDraft(event.target.value), setFailure(null))}
        onBlur={save}
      />
      {failure && (
        <p id={failureId} role="alert" className="ink-cost-failure">
          {failure}
        </p>
      )}
    </form>
  );
}
