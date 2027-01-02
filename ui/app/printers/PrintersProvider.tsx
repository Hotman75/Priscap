import { type ReactNode, useEffect, useMemo, useState } from 'react';
import type { Bridge, HealthCause, PrinterList } from '../../bridge';
import { type Printers, PrintersContext } from './printers';
import { isSilent } from './wording';

const usualDelay = 30_000;
/** Looking for a printer that is turned off asks the whole network: less often. */
const unreachableDelay = 120_000;

type ReadCauses = ReadonlyMap<string, ReadonlySet<string>>;
const none: ReadonlySet<string> = new Set();

/** One for each thing the cause is about: a second cartridge that runs low is news, and so is another message. */
const keysOf = ({ kind, subjects, message }: HealthCause) =>
  subjects.length > 0 ? subjects.map((place) => `${kind} ${place}`) : [message ? `${kind} ${message}` : kind];

/** Forgets what is over. A printer that does not answer says nothing about it. */
function stillThere(read: ReadCauses, { printers }: PrinterList): ReadCauses {
  const kept = printers.map(({ id, health }) => {
    const known = read.get(id) ?? none;
    const current = new Set(health.causes.flatMap(keysOf));
    // Its words may be missing from one reading, and come back in the next.
    const hasUnknown = health.causes.some(({ kind }) => kind === 'other');
    return [id, isSilent(health) ? known : new Set([...known].filter((key) => current.has(key) || (hasUnknown && key.startsWith('other'))))] as const;
  });
  return new Map(kept);
}

interface Props {
  bridge: Bridge;
  initial: PrinterList;
  children: ReactNode;
}

export function PrintersProvider({ bridge, initial, children }: Props) {
  const [list, setList] = useState(initial);
  const [moved, setMoved] = useState<ReadonlySet<string>>(new Set());
  const [read, setRead] = useState<ReadCauses>(new Map());
  const [readRefills, setReadRefills] = useState(none);
  const selected = list.printers.find(({ id }) => id === list.selectedId) ?? null;
  const selectedId = selected?.id;
  const isUnreachable = selected?.health.state === 'unreachable';

  useEffect(
    () =>
      bridge.on('printers.changed', (next) => {
        setList(next);
        setRead((all) => stillThere(all, next));
      }),
    [bridge],
  );
  useEffect(() => bridge.on('printers.foundAgain', ({ id }) => setMoved((all) => new Set(all).add(id))), [bridge]);

  useEffect(() => {
    if (!selectedId) return;
    const refresh = () => {
      // The list itself says when the printer does not answer: a failure here adds nothing.
      if (document.visibilityState === 'visible') bridge.call('printers.refresh', { id: selectedId }).catch(() => {});
    };
    refresh();
    document.addEventListener('visibilitychange', refresh);
    return () => document.removeEventListener('visibilitychange', refresh);
  }, [bridge, selectedId]);

  useEffect(() => {
    if (!selectedId) return;
    const timer = setInterval(
      () => {
        if (document.visibilityState === 'visible') bridge.call('printers.refresh', { id: selectedId }).catch(() => {});
      },
      isUnreachable ? unreachableDelay : usualDelay,
    );
    return () => clearInterval(timer);
  }, [bridge, selectedId, isUnreachable]);

  const printers = useMemo<Printers>(
    () => ({
      bridge,
      all: list.printers,
      selected,
      hasMoved: !!selectedId && moved.has(selectedId),
      dismissMoved: () => setMoved((all) => new Set([...all].filter((id) => id !== selectedId))),
      isRead: (cause) => {
        const known = (selectedId && read.get(selectedId)) || none;
        return keysOf(cause).every((key) => known.has(key));
      },
      markRead: (cause) => {
        if (selectedId) setRead((all) => new Map(all).set(selectedId, new Set([...(all.get(selectedId) ?? none), ...keysOf(cause)])));
      },
      readRefills,
      markRefillsRead: (keys) => setReadRefills((all) => new Set([...all, ...keys])),
    }),
    [bridge, list, moved, read, readRefills, selected, selectedId],
  );

  return <PrintersContext value={printers}>{children}</PrintersContext>;
}
