import type { RefObject } from 'react';
import { ToggleButton } from 'react-aria-components';
import './segment.css';
import './choices.css';

interface Props<T extends string | number> {
  /** What is chosen, for who cannot see the row it stands in. */
  label: string;
  /** None of the options when it is at something else. */
  value: T | null;
  options: readonly { value: T; text: string }[];
  isBusy?: boolean;
  /** To give the focus back to it. */
  group?: RefObject<HTMLDivElement | null>;
  onChoose(value: T): void;
}

/** A few values that act at once: unlike in a Segment, the arrows choose nothing on the way. */
export function Choices<T extends string | number>({ label, value, options, isBusy = false, group, onChoose }: Props<T>) {
  return (
    <div ref={group} role="group" aria-label={label} aria-busy={isBusy} className="segment-options choices">
      {options.map((option) => (
        <ToggleButton
          key={option.value}
          className="segment-option"
          isSelected={option.value === value}
          // Not disabled meanwhile: the focus would be lost.
          onChange={() => !isBusy && option.value !== value && onChoose(option.value)}
        >
          {option.text}
        </ToggleButton>
      ))}
    </div>
  );
}
