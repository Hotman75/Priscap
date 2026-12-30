import { useCallback, useState } from 'react';
import { BridgeError } from '../../bridge';

export interface Action {
  isRunning: boolean;
  failure: BridgeError | null;
  /** @returns whether it worked. */
  run(work: () => Promise<unknown>): Promise<boolean>;
  /** The failure is no longer worth showing. */
  forget(): void;
}

/** What the core said, or that something unforeseen happened. */
export const failureOf = (error: unknown) => (error instanceof BridgeError ? error : new BridgeError('error.unexpected'));

/** Runs a command of the core for a button: one at a time, with its failure to show. */
export function useAction(): Action {
  const [isRunning, setRunning] = useState(false);
  const [failure, setFailure] = useState<BridgeError | null>(null);

  const run = useCallback(async (work: () => Promise<unknown>) => {
    setFailure(null);
    setRunning(true);
    try {
      await work();
      return true;
    } catch (error) {
      setFailure(failureOf(error));
      return false;
    } finally {
      setRunning(false);
    }
  }, []);

  const forget = useCallback(() => setFailure(null), []);

  return { isRunning, failure, run, forget };
}
