import type { ButtonHTMLAttributes } from 'react';
import './button.css';

interface Props extends ButtonHTMLAttributes<HTMLButtonElement> {
  /** Main: at most one on a screen. Quiet: goes back, or stands in a toolbar. */
  kind?: 'main' | 'plain' | 'quiet';
  /** It keeps the keyboard focus, which a button disabled by the browser would lose. */
  disabled?: boolean;
}

export function Button({ kind = 'plain', className = '', type = 'button', disabled = false, onClick, ...rest }: Props) {
  return (
    <button
      type={type}
      className={`button button-${kind} ${className}`}
      aria-disabled={disabled || undefined}
      onClick={(event) => (disabled ? event.preventDefault() : onClick?.(event))}
      {...rest}
    />
  );
}
