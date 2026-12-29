import { useEffect, useRef, useState } from 'react';
import { BridgeError, type Commands, type PrinterCard } from '../../bridge';
import { usePrinters } from '../printers/printers';

type CostCommand = 'printers.pageCosts' | 'printers.cartridgeLog' | 'printers.costComparison';

/** Something worked out from the levels of the cartridges and the prices, read again when they change. */
export function useCosts<N extends CostCommand>(command: N, { id, health }: PrinterCard) {
  type Costs = Commands[N]['response'];
  const { bridge } = usePrinters();
  const [data, setData] = useState<Costs>();
  const [failure, setFailure] = useState<BridgeError | null>(null);
  const [attempt, setAttempt] = useState(0);
  // The cartridges may become known, or drop, while this is shown.
  const levels = health.supplies.map(({ colors, percent }) => `${colors.join()}:${percent}`).join(' ');

  // Answers may cross: only that of the last request is shown.
  const lastRequest = useRef(0);
  const lastWriting = useRef<Promise<unknown>>(Promise.resolve());
  const latest = useRef<Costs>(undefined);

  useEffect(() => {
    const read = () => {
      const request = ++lastRequest.current;
      const isLast = () => request === lastRequest.current;
      bridge.call(command, { id }).then(
        (answer) => isLast() && ((latest.current = answer), setData(answer), setFailure(null)),
        (error: unknown) => isLast() && setFailure(error instanceof BridgeError ? error : new BridgeError('error.unexpected')),
      );
    };
    read();
    const stop = bridge.on('printers.pageCostsChanged', (changed) => changed.id === id && read());
    return () => {
      stop();
      lastRequest.current++;
    };
  }, [bridge, command, id, levels, attempt]);

  return {
    data,
    failure,
    retry: () => (setFailure(null), setAttempt(attempt + 1)),
    /** One writing after the other, each from what the one before left. */
    write(change: (current: Costs) => Promise<Costs>): Promise<void> {
      const writing = lastWriting.current.then(async () => {
        const written = await change(latest.current!);
        lastRequest.current++;
        latest.current = written;
        setData(written);
      });
      lastWriting.current = writing.catch(() => undefined);
      return writing;
    },
  };
}
