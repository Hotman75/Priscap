import { useCallback, useEffect, useRef, useState } from 'react';
import { BridgeError, type PrinterCard, type TroubleFinding, type TroubleRepair, type TroubleRepairOutcome, type TroubleStep } from '../../bridge';
import { usePrinters } from '../printers/printers';

export const steps: readonly TroubleStep[] = ['network', 'printer', 'message', 'queue', 'windows'];

/** What ends without the app being told: it looks again by itself. */
const looksAgainEvery: Partial<Record<string, { step: TroubleStep; delay: number }>> = {
  noNetwork: { step: 'network', delay: 5000 },
  noAnswer: { step: 'printer', delay: 15_000 },
};

export type Findings = Readonly<Partial<Record<TroubleStep, TroubleFinding>>>;

interface Search {
  findings: Findings;
  /** The step under way. */
  at: TroubleStep | null;
  failure: BridgeError | null;
}

/** What was agreed to and not done, or not known to be. */
export type RepairProblem = Exclude<TroubleRepairOutcome, 'done' | 'changed'>;

export interface Troubleshooting extends Search {
  /** What stands in the way. */
  cause: TroubleFinding | undefined;
  /** What stood in the way earlier, and no longer does, with the documents that wait now. */
  settled: TroubleFinding | undefined;
  isOver: boolean;
  isRepairing: boolean;
  /** The repair was agreed to, and could not be done. */
  problem: RepairProblem | null;
  canUndo: boolean;
  look(): void;
  repair(): void;
  undo(): void;
}

const failureOf = (error: unknown) => (error instanceof BridgeError ? error : new BridgeError('error.unexpected'));

/** Looks for what prevents the printer from printing, step after step, and stops at the first cause. */
export function useTroubleshooting({ id, health }: PrinterCard): Troubleshooting {
  const { bridge } = usePrinters();
  const [search, setSearch] = useState<Search>({ findings: {}, at: 'network', failure: null });
  const [last, setLast] = useState<{ step: TroubleStep; finding: TroubleFinding }>();
  const [repaired, setRepaired] = useState<readonly TroubleRepair[]>([]);
  const [isRepairing, setRepairing] = useState(false);
  const [problem, setProblem] = useState<RepairProblem | null>(null);
  const running = useRef<AbortController>(undefined);

  const lookFrom = useCallback(
    async (first: TroubleStep, known?: TroubleFinding) => {
      running.current?.abort();
      const { signal } = (running.current = new AbortController());
      const start = steps.indexOf(first);
      const keep = ({ findings }: Search) => Object.fromEntries(steps.slice(0, start).flatMap((step) => (findings[step] ? [[step, findings[step]]] : [])));
      setProblem(null);
      setSearch((current) => ({ findings: keep(current), at: first, failure: null }));
      try {
        for (const step of steps.slice(start)) {
          setSearch((current) => ({ ...current, at: step }));
          const finding = step === first && known ? known : await bridge.call('trouble.check', { id, step }, signal);
          if (signal.aborted) return;
          setSearch((current) => ({ ...current, findings: { ...current.findings, [step]: finding } }));
          if (finding.outcome === 'cause') {
            setLast({ step, finding });
            break;
          }
        }
        setSearch((current) => ({ ...current, at: null }));
      } catch (error) {
        if (!signal.aborted) setSearch((current) => ({ ...current, at: null, failure: failureOf(error) }));
      }
    },
    [bridge, id],
  );

  useEffect(() => {
    void lookFrom('network');
    return () => running.current?.abort();
  }, [lookFrom]);

  const { findings, at, failure } = search;
  const cause = at ? undefined : steps.map((step) => findings[step]).find((finding) => finding?.outcome === 'cause');
  const kind = cause?.cause;

  const watched = kind && looksAgainEvery[kind];
  useEffect(() => {
    if (!watched) return;
    const control = new AbortController();
    let timer: ReturnType<typeof setTimeout>;
    const wait = () => {
      timer = setTimeout(async () => {
        const finding = await bridge.call('trouble.check', { id, step: watched.step }, control.signal).catch(() => null);
        if (control.signal.aborted) return;
        if (finding && finding.outcome !== 'cause') void lookFrom(watched.step, finding);
        else wait();
      }, watched.delay);
    };
    wait();
    return () => {
      clearTimeout(timer);
      control.abort();
    };
  }, [bridge, id, watched, lookFrom]);

  // The printer is asked now and then anyway: when it says something else, perhaps it is over.
  useEffect(() => {
    if (kind !== 'printerMessage') return;
    const control = new AbortController();
    bridge.call('trouble.check', { id, step: 'message' }, control.signal).then(
      ({ outcome }) => {
        if (!control.signal.aborted && outcome !== 'cause') void lookFrom('printer');
      },
      () => {},
    );
    return () => control.abort();
  }, [bridge, id, kind, health, lookFrom]);

  const change = async (command: 'trouble.repair' | 'trouble.undo', repair: TroubleRepair) => {
    setRepairing(true);
    setProblem(null);
    try {
      const { outcome } = await bridge.call(command, repair);
      if (command === 'trouble.undo') {
        if (outcome === 'done' || outcome === 'changed') setRepaired((all) => all.filter((one) => one !== repair));
      }
      // Deleting a document is not something to take back. What comes late may be.
      else if ((outcome === 'done' || outcome === 'late') && !repair.document) setRepaired((all) => [...all.filter((one) => one.cause !== repair.cause || one.queue !== repair.queue), repair]);
      if (outcome !== 'done' && outcome !== 'changed') return setProblem(outcome);
      if (command === 'trouble.undo') setLast(undefined);
      await lookFrom('queue');
    } catch (error) {
      setSearch((current) => ({ ...current, failure: failureOf(error) }));
    } finally {
      setRepairing(false);
    }
  };

  const isOver = !at && !cause && !failure;
  // A repair whose cause is there again, or still is, has nothing to take back.
  const latest = repaired.filter((one) => one.cause !== cause?.cause || one.queue !== cause.queue).at(-1);
  return {
    ...search,
    cause,
    // Not looked at this time, it may still be there.
    settled: isOver && last && findings[last.step]?.outcome === 'fine' ? { ...last.finding, others: findings.queue?.others ?? null } : undefined,
    isOver,
    isRepairing,
    problem,
    canUndo: !at && !!latest,
    look: () => void lookFrom('network'),
    repair: () => {
      if (cause?.cause && cause.queue) void change('trouble.repair', { id, cause: cause.cause, queue: cause.queue, document: cause.document });
    },
    undo: () => {
      if (latest) void change('trouble.undo', latest);
    },
  };
}
