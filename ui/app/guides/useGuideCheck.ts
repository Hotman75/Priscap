import { useEffect, useRef, useState } from 'react';
import type { HealthCause, PrinterCard } from '../../bridge';
import { lookAgain } from '../printers/lookAgain';
import { usePrinters } from '../printers/printers';
import { useAction, type Action } from '../printers/useAction';
import { isSilent } from '../printers/wording';
import { type GuideKind, remaining } from './guides';

export interface GuideCheck {
  checking: Action;
  /** The moves were made, and the printer still complains. */
  left: HealthCause | undefined;
  /** The moves were made, and the printer says nothing: perhaps it was switched off to make them. */
  isUnheard: boolean;
  tell(): void;
}

/**
 * The user made the moves: asks the printer whether all is well, and leaves the guide if it is.
 * @param printer Nothing when it is not the printer that can tell: the guide is left at once.
 */
export function useGuideCheck(kind: GuideKind, printer: PrinterCard | undefined, onSettled: () => void): GuideCheck {
  const { bridge } = usePrinters();
  const checking = useAction();
  const [step, setStep] = useState<'following' | 'asking' | 'answered' | 'settled'>('following');
  const cause = printer && remaining(kind, printer.health);
  const isUnheard = printer !== undefined && isSilent(printer.health);
  const latest = useRef({ isDoubtful: false, onSettled });
  useEffect(() => {
    latest.current = { isDoubtful: cause !== undefined || isUnheard, onSettled };
  });

  // Only what the user asked for closes the guide: not a cover that they open to follow it, even again.
  if (step === 'asking' && !checking.isRunning) {
    if (checking.failure) setStep('following');
    else setStep(cause || isUnheard ? 'answered' : 'settled');
  }
  useEffect(() => {
    if (step === 'settled') latest.current.onSettled();
  }, [step]);

  return {
    checking,
    left: step === 'answered' ? cause : undefined,
    isUnheard: step === 'answered' && isUnheard,
    tell: () => {
      if (!printer) return onSettled();
      const { id } = printer;
      setStep('asking');
      void checking.run(() => lookAgain(() => bridge.call('printers.refresh', { id }), () => latest.current.isDoubtful));
    },
  };
}
