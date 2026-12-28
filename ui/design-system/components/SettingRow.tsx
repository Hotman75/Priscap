import type { ReactNode } from 'react';
import './setting-row.css';

interface Props {
  label: string;
  /** The field that the label names. */
  fieldId?: string;
  /** Under the row: an error, or a word on the choice. */
  note?: ReactNode;
  children: ReactNode;
}

/** A setting on one line: its name on the left, its value on the right. */
export function SettingRow({ label, fieldId, note, children }: Props) {
  return (
    <div className="setting-row">
      {fieldId ? <label htmlFor={fieldId}>{label}</label> : <span>{label}</span>}
      <div className="setting-row-value">{children}</div>
      {note}
    </div>
  );
}
