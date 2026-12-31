import { useCallback, useRef, useState } from 'react';
import type { Bridge, DocumentChoice, OpenedDocument, TakenFile } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';

/** The core refuses to print more of them in one go. */
export const mostTogether = 50;

export interface LockedDocument {
  id: string;
  name: string;
  /** Others came with it: it can be left out. */
  isOneOfMany: boolean;
}

export interface OpenDocument {
  /** What is printed: the only document, or all of them as one. */
  document: OpenedDocument | null;
  /** The documents as they were chosen, in the order of printing. */
  parts: readonly OpenedDocument[];
  /** Changes when other documents take their place, not when one is added or removed. */
  batch: number;
  /** The document as it was first shown: the same once its words are corrected. */
  origin: string | null;
  /** Waits for its password. */
  locked: LockedDocument | null;
  /** Names of the files that could not be opened among several. */
  skipped: readonly string[];
  /** Some were left out: there were more than {@link mostTogether}. */
  isFull: boolean;
  opening: Action;
  choose(): void;
  /** Chooses one more. */
  add(): void;
  /** @param isAdding Rather than taking the place of what is open. */
  drop(files: readonly File[], isAdding: boolean): void;
  /** Like {@link drop}, for files that the core already holds. @param isCut There were more than there is room for. */
  receive(files: readonly TakenFile[], isAdding: boolean, isCut: boolean): void;
  /** Takes a document that the core has just made. */
  take(ask: () => Promise<OpenedDocument>): void;
  /** Puts what the core makes of the open document in its place, unless another one came meanwhile. The settings stay. */
  replace(id: string, ask: () => Promise<OpenedDocument>): void;
  unlock(password: string): void;
  remove(id: string): void;
  /** Closes everything, or gives up on the locked file. */
  close(): void;
}

interface Source {
  /** Empty until the user has chosen. */
  name: string;
  /** Its password was just given: a wrong one is asked again. */
  isUnlocking?: boolean;
  ask(): Promise<DocumentChoice>;
}

/** Files opened one after the other, then shown together. */
interface Arrival {
  waiting: Source[];
  opened: OpenedDocument[];
  skipped: string[];
  /** Of a file without a name to give. */
  failure?: unknown;
  isMany: boolean;
  isAdding: boolean;
  isFull: boolean;
  /** How many times everything had been closed when it came. */
  closing: number;
}

interface Shown {
  document: OpenedDocument | null;
  parts: readonly OpenedDocument[];
  batch: number;
  origin: string | null;
  skipped: readonly string[];
  isFull: boolean;
}

const nothing: Shown = { document: null, parts: [], batch: 0, origin: null, skipped: [], isFull: false };

/** The documents to print, in one go when there are several. */
export function useDocument(bridge: Bridge): OpenDocument {
  const [shown, setShown] = useState(nothing);
  const [locked, setLocked] = useState<LockedDocument | null>(null);
  const opening = useAction();
  const { run, forget } = opening;
  const latest = useRef(nothing);
  /** Being opened: files dropped meanwhile join it. */
  const active = useRef<Arrival | null>(null);
  /** Stopped at a file that wants its password. */
  const paused = useRef<Arrival | null>(null);
  /** The file being unlocked, and whether the user has given up on it. */
  const unlocking = useRef<{ isLeftOut: boolean } | null>(null);
  /** What came before the user closed everything is not wanted any more. */
  const closings = useRef(0);
  const queue = useRef({ length: 0, end: Promise.resolve() });

  const free = useCallback(
    (documents: readonly (OpenedDocument | null)[]) => {
      for (const each of documents) if (each) bridge.call('documents.close', { id: each.id }).catch(() => {});
    },
    [bridge],
  );

  const show = useCallback(
    (next: Shown) => {
      const { document, parts } = latest.current;
      const kept = new Set([next.document, ...next.parts].map((each) => each?.id));
      latest.current = next;
      setShown(next);
      free([...new Set([document, ...parts])].filter((each) => each && !kept.has(each.id)));
    },
    [free],
  );

  const join = useCallback(
    async (parts: readonly OpenedDocument[]) =>
      parts.length > 1 ? bridge.call('documents.join', { ids: parts.map(({ id }) => id) }) : (parts[0] ?? null),
    [bridge],
  );

  /** What waits for a password makes way. */
  const abandon = useCallback(() => {
    free(paused.current?.opened.splice(0) ?? []);
    paused.current = null;
  }, [free]);

  /** Opens what waits. Stops at a locked file, to go on once it is unlocked or left out. */
  const openWaiting = useCallback(
    async (arrival: Arrival): Promise<'opened' | 'locked' | 'unwanted'> => {
      const { waiting, opened, skipped } = arrival;
      const before = arrival.isAdding ? latest.current.parts.length : 0;
      const isUnwanted = () => arrival.closing !== closings.current;
      while (waiting.length > 0) {
        if (before + opened.length >= mostTogether) {
          arrival.isFull = true;
          waiting.length = 0;
          break;
        }
        const source = waiting.shift()!;
        let choice: DocumentChoice;
        try {
          choice = await source.ask();
        } catch (error) {
          if (isUnwanted()) return 'unwanted';
          if (!arrival.isMany || source.isUnlocking) throw error;
          if (source.name) skipped.push(source.name);
          else arrival.failure = error;
          continue;
        }
        if (isUnwanted()) {
          free([choice.document]);
          return 'unwanted';
        }
        if (choice.status === 'canceled') continue;
        // Only now: giving up on another file leaves the locked one there.
        if (paused.current && paused.current !== arrival) {
          // What failed beside the locked file has not been said yet.
          skipped.push(...paused.current.skipped);
          arrival.failure ??= paused.current.failure;
          abandon();
        }
        paused.current = null;
        setLocked(null);
        if (choice.status === 'locked') {
          paused.current = arrival;
          setLocked({ id: choice.lockedId!, name: choice.name, isOneOfMany: arrival.isMany });
          return 'locked';
        }
        opened.push(choice.document!);
      }
      return 'opened';
    },
    [abandon, free],
  );

  const receive = useCallback(
    async (arrival: Arrival) => {
      active.current = arrival;
      const { opened, isAdding } = arrival;
      try {
        for (;;) {
          const outcome = await openWaiting(arrival);
          if (outcome === 'unwanted') free(opened.splice(0));
          if (outcome !== 'opened') return;
          if (paused.current === arrival) paused.current = null;
          if (!paused.current) setLocked(null);
          const skipped = [...arrival.skipped];
          if (opened.length === 0) {
            // Said again with those that still wait for a password.
            paused.current?.skipped.push(...skipped);
            show({ ...latest.current, skipped, isFull: arrival.isFull });
            if (arrival.failure) throw arrival.failure;
            return;
          }

          const { parts: before, batch } = latest.current;
          const parts = isAdding ? [...before, ...opened] : [...opened];
          let document: OpenedDocument | null;
          try {
            document = await join(parts);
          } catch (error) {
            free(opened.splice(0));
            if (arrival.closing !== closings.current) return;
            // Neither those that failed before nor those that came meanwhile go without a word.
            show({ ...latest.current, skipped: [...skipped, ...arrival.waiting.map(({ name }) => name).filter(Boolean)], isFull: arrival.isFull });
            throw error;
          }
          const isJoined = parts.length > 1;
          if (arrival.closing !== closings.current) return free([...opened.splice(0), isJoined ? document : null]);
          // Others were dropped while these were put together.
          if (arrival.waiting.length > 0) {
            free([isJoined ? document : null]);
            continue;
          }
          show({ document, parts, batch: isAdding && before.length > 0 ? batch : batch + 1, origin: document?.id ?? null, skipped, isFull: arrival.isFull });
          if (arrival.failure) throw arrival.failure;
          return;
        }
      } finally {
        if (active.current === arrival) active.current = null;
      }
    },
    [free, join, openWaiting, show],
  );

  /** One thing at a time, in the order asked. */
  const enqueue = useCallback(
    (work: () => Promise<void>) => {
      const closing = closings.current;
      const waiting = queue.current;
      waiting.length++;
      waiting.end = waiting.end.then(async () => {
        if (closing === closings.current) await run(work);
        waiting.length--;
      });
    },
    [run],
  );
  const isBusy = () => queue.current.length > 0;

  const open = (sources: Source[], isAdding = false, isFull = false) => {
    const arrival: Arrival = { waiting: sources, opened: [], skipped: [], isMany: sources.length > 1, isAdding, isFull, closing: closings.current };
    enqueue(() => {
      if (latest.current.skipped.length > 0 || latest.current.isFull) show({ ...latest.current, skipped: [], isFull: false });
      return receive(arrival);
    });
  };

  const pick = (isAdding: boolean) => {
    if (!isBusy()) open([{ name: '', ask: () => bridge.call('documents.choose', {}) }], isAdding);
  };

  /** Files that come by themselves: they join those still on their way. */
  const bring = (sources: Source[], isAdding: boolean, isCut = false) => {
    const others = active.current ?? (paused.current?.isMany ? paused.current : null);
    if (!others) return open(sources, isAdding, isCut);
    others.waiting.push(...sources);
    others.isMany = true;
    others.isFull ||= isCut;
    setLocked((current) => current && { ...current, isOneOfMany: true });
  };

  return {
    ...shown,
    locked,
    opening,
    choose: () => pick(false),
    add: () => pick(true),
    // One by one: the core takes a single file each time.
    drop: (files, isAdding) =>
      bring(files.map((file) => ({ name: file.name, ask: async () => bridge.call('documents.openDropped', { token: bridge.handOver([file]) }) })), isAdding),
    receive: (files, isAdding, isCut) =>
      bring(files.map(({ name, token }) => ({ name, ask: () => bridge.call('documents.openDropped', { token }) })), isAdding, isCut),
    take: (ask) =>
      open([
        {
          name: '',
          ask: async () => {
            const made = await ask();
            return { status: 'opened', document: made, lockedId: null, name: made.name };
          },
        },
      ]),
    replace: (id, ask) => {
      const closing = closings.current;
      enqueue(async () => {
        if (latest.current.document?.id !== id) return;
        const made = await ask();
        if (closing !== closings.current) return free([made]);
        show({ ...latest.current, document: made, parts: [made], skipped: [], isFull: false });
      });
    },
    unlock: (password) => {
      const arrival = paused.current;
      if (!locked || !arrival || isBusy()) return;
      const { id: lockedId, name } = locked;
      const attempt = { isLeftOut: false };
      unlocking.current = attempt;
      const leftOut: DocumentChoice = { status: 'canceled', document: null, lockedId: null, name };
      const ask = async () => {
        try {
          const choice = await bridge.call('documents.unlock', { lockedId, password });
          if (!attempt.isLeftOut) return choice;
          free([choice.document]);
          return leftOut;
        } catch (error) {
          if (attempt.isLeftOut) return leftOut;
          throw error;
        } finally {
          unlocking.current = null;
        }
      };
      arrival.waiting.unshift({ name, isUnlocking: true, ask });
      enqueue(() => receive(arrival));
    },
    remove: (id) => {
      if (isBusy()) return;
      const closing = closings.current;
      enqueue(async () => {
        const parts = latest.current.parts.filter((part) => part.id !== id);
        const document = await join(parts);
        if (closing !== closings.current) return free(parts.length > 1 ? [document] : []);
        show({ ...latest.current, document, parts, origin: document?.id ?? null, skipped: [], isFull: false });
      });
    },
    close: () => {
      forget();
      const arrival = paused.current;
      setLocked(null);
      if (!locked) {
        closings.current++;
        active.current = null;
        abandon();
        show({ ...nothing, batch: latest.current.batch + 1 });
      } else if (unlocking.current) {
        unlocking.current.isLeftOut = true;
      } else if (arrival && !arrival.failure && arrival.waiting.length + arrival.opened.length === 0) {
        // Nothing to go on with: what else is being opened keeps its say.
        paused.current = null;
        if (arrival.skipped.length > 0) show({ ...latest.current, skipped: [...arrival.skipped] });
      } else if (arrival) {
        enqueue(async () => {
          if (paused.current === arrival) await receive(arrival);
        });
      }
    },
  };
}
