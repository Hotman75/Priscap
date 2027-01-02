import { type FormEvent, useId, useState } from 'react';
import type { ReferenceNoted, SupplyChoice } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { usePreferences } from '../preferences/preferences';
import { failureOf } from '../printers/useAction';
import './references-form.css';

interface Props {
  choices: readonly SupplyChoice[];
  /** By key. */
  titles: ReadonlyMap<string, string>;
  onSave(references: ReferenceNoted[]): Promise<void>;
  /** Given when there is something to go back to. */
  onCancel?(): void;
}

/** What the user reads on the cartridges in place. A field left empty is a reference not known. */
export function ReferencesForm({ choices, titles, onSave, onCancel }: Props) {
  const { t } = usePreferences();
  const [drafts, setDrafts] = useState<Readonly<Record<string, string>>>({});
  const [failure, setFailure] = useState<string | null>(null);
  const [isSaving, setSaving] = useState(false);
  const id = useId();
  const valueOf = ({ key, reference }: SupplyChoice) => drafts[key] ?? reference ?? '';

  const cancel = () => {
    setDrafts({});
    setFailure(null);
    onCancel?.();
  };

  const save = (event: FormEvent) => {
    event.preventDefault();
    if (isSaving) return;
    const changed = choices
      .map((choice) => ({ key: choice.key, reference: valueOf(choice).trim() || null, before: choice.reference }))
      .filter(({ reference, before }) => reference !== before);
    if (changed.length === 0) return onCancel ? cancel() : setFailure(t('buying.note.empty'));
    setSaving(true);
    onSave(changed.map(({ key, reference }) => ({ key, reference }))).then(
      () => {
        setSaving(false);
        setDrafts({});
      },
      (error: unknown) => {
        setSaving(false);
        const { code, parameters } = failureOf(error);
        setFailure(t(code, parameters));
      },
    );
  };

  return (
    <form className="references-form" onSubmit={save}>
      {choices.map((choice) => (
        <div key={choice.key} className="text-field">
          <label htmlFor={`${id}${choice.key}`}>{titles.get(choice.key)}</label>
          <div>
            <input
              id={`${id}${choice.key}`}
              type="text"
              value={valueOf(choice)}
              maxLength={40}
              autoComplete="off"
              autoCapitalize="characters"
              spellCheck={false}
              aria-describedby={`${id}how${failure ? ` ${id}failure` : ''}`}
              onChange={(event) => {
                setDrafts({ ...drafts, [choice.key]: event.target.value });
                setFailure(null);
              }}
            />
          </div>
        </div>
      ))}
      <p id={`${id}how`} className="page-note">{t('buying.note.how')}</p>
      {failure && (
        <p id={`${id}failure`} role="alert" className="references-failure">
          {failure}
        </p>
      )}
      <div className="references-actions">
        <Button kind="main" type="submit" disabled={isSaving}>{t('buying.note.save')}</Button>
        {onCancel && <Button kind="quiet" disabled={isSaving} onClick={cancel}>{t('buying.note.cancel')}</Button>}
      </div>
    </form>
  );
}
