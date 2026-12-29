import './switch.css';

interface Props {
  label: string;
  isOn: boolean;
  onChange(isOn: boolean): void;
}

/** Turns something on or off at once. Its name is written beside it by the row it stands in. */
export function Switch({ label, isOn, onChange }: Props) {
  return <button type="button" role="switch" className="switch" aria-label={label} aria-checked={isOn} onClick={() => onChange(!isOn)} />;
}
