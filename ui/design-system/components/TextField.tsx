import { type FormEvent, type ReactNode, useId } from 'react';
import './text-field.css';

interface Props {
  label: string;
  value: string;
  onChange(value: string): void;
  onSubmit(): void;
  placeholder?: string;
  maxLength?: number;
  /** The button that sends what was typed. */
  children: ReactNode;
}

export function TextField({ label, value, onChange, onSubmit, placeholder, maxLength, children }: Props) {
  const id = useId();
  const submit = (event: FormEvent) => {
    event.preventDefault();
    onSubmit();
  };
  return (
    <form className="text-field" onSubmit={submit}>
      <label htmlFor={id}>{label}</label>
      <div>
        <input
          id={id}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          placeholder={placeholder}
          maxLength={maxLength}
          autoComplete="off"
          spellCheck={false}
        />
        {children}
      </div>
    </form>
  );
}
