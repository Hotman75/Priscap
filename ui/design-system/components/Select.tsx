import './select.css';

interface Props<T extends string> {
  id?: string;
  /** Where no text on the screen names it. */
  label?: string;
  value: T;
  options: readonly { value: T; text: string }[];
  onChange(value: T): void;
}

/** One choice among many. The list is the one of Windows, for the keyboard and screen readers. */
export function Select<T extends string>({ id, label, value, options, onChange }: Props<T>) {
  return (
    <select id={id} aria-label={label} className="select" value={value} onChange={(event) => onChange(event.target.value as T)}>
      {options.map((option) => (
        <option key={option.value} value={option.value}>
          {option.text}
        </option>
      ))}
    </select>
  );
}
