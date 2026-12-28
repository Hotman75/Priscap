import { Minus, Plus } from 'lucide-react';
import { Button, Group, Input, NumberField as Field } from 'react-aria-components';
import './number-field.css';

interface Props {
  label: string;
  value: number;
  min: number;
  max: number;
  step?: number;
  /** What the two buttons do, for screen readers. */
  fewer: string;
  more: string;
  onChange(value: number): void;
}

export function NumberField({ label, value, min, max, step, fewer, more, onChange }: Props) {
  return (
    <Field
      className="number-field"
      aria-label={label}
      value={value}
      minValue={min}
      maxValue={max}
      step={step}
      // An emptied field gives no number: the last one stays.
      onChange={(next) => onChange(Number.isNaN(next) ? value : next)}
    >
      <Group>
        <Button slot="decrement" aria-label={fewer}>
          <Minus size={16} aria-hidden />
        </Button>
        <Input />
        <Button slot="increment" aria-label={more}>
          <Plus size={16} aria-hidden />
        </Button>
      </Group>
    </Field>
  );
}
