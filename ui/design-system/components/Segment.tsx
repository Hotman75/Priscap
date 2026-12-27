import { Label, Radio, RadioGroup } from 'react-aria-components';
import './segment.css';

interface Props<T extends string> {
  label: string;
  value: T;
  options: readonly { value: T; text: string }[];
  onChange(value: T): void;
}

export function Segment<T extends string>({ label, value, options, onChange }: Props<T>) {
  return (
    <RadioGroup className="segment" value={value} onChange={(next) => onChange(next as T)} orientation="horizontal">
      <Label className="segment-label">{label}</Label>
      <div className="segment-options">
        {options.map((option) => (
          <Radio key={option.value} value={option.value} className="segment-option">
            {option.text}
          </Radio>
        ))}
      </div>
    </RadioGroup>
  );
}
