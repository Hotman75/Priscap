import { act, cleanup, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { type Printers, PrintersContext } from '../../app/printers/printers';
import { useTroubleshooting } from '../../app/trouble/useTroubleshooting';
import { summarize } from '../../app/trouble/wording';
import type { PrinterCard, TroubleCause, TroubleFinding, TroubleStep } from '../../bridge';
import { BridgeError } from '../../bridge/client';

beforeEach(() => void vi.useFakeTimers());
afterEach(() => (cleanup(), vi.useRealTimers()));

const fine: TroubleFinding = { outcome: 'fine', note: null, cause: null, queue: null, document: null, others: null };
const found = (cause: TroubleCause, part: Partial<TroubleFinding> = {}): TroubleFinding => ({ ...fine, outcome: 'cause', cause, ...part });
const card = (state = 'ready') => ({ id: 'one', name: 'Office', model: 'Model 5', health: { state, causes: [] } }) as unknown as PrinterCard;

type World = Partial<Record<TroubleStep, TroubleFinding | Error>>;

async function setUp(world: World, repair: (command: string) => string = () => 'done') {
  const checked: TroubleStep[] = [];
  const changes: unknown[] = [];
  const call = vi.fn(async (command: string, request: { step: TroubleStep }) => {
    if (command !== 'trouble.check') {
      changes.push([command, request]);
      return { outcome: repair(command) };
    }
    checked.push(request.step);
    const finding = world[request.step] ?? fine;
    if (finding instanceof Error) throw finding;
    return finding;
  });
  const context = { bridge: { call } } as unknown as Printers;
  const wrapper = ({ children }: { children: ReactNode }) => <PrintersContext value={context}>{children}</PrintersContext>;
  const { result, rerender, unmount } = renderHook(({ printer }) => useTroubleshooting(printer), { wrapper, initialProps: { printer: card() } });
  const wait = (time: number) => act(() => vi.advanceTimersByTimeAsync(time));
  await wait(0);
  return { checked, changes, wait, unmount, trouble: () => result.current, become: (printer: PrinterCard) => rerender({ printer }) };
}

test('everything is checked in order, and nothing is found', async () => {
  const { checked, trouble } = await setUp({});
  expect(checked).toEqual(['network', 'printer', 'message', 'queue', 'windows']);
  expect(trouble()).toMatchObject({ at: null, isOver: true, canUndo: false, settled: undefined });
});

test('the search stops at the first cause', async () => {
  const { checked, trouble } = await setUp({ message: found('printerMessage'), queue: found('queuePaused') });
  expect(checked).not.toContain('queue');
  expect(trouble().cause?.cause).toBe('printerMessage');
  expect(trouble().isOver).toBe(false);
});

test('a printer switched on again is found without a click', async () => {
  const world: World = { printer: found('noAnswer') };
  const { checked, trouble, wait } = await setUp(world);
  await wait(15_000);
  expect(trouble().cause?.cause).toBe('noAnswer');
  delete world.printer;
  checked.length = 0;
  await wait(15_000);
  // What that look found is kept: the printer is not asked twice.
  expect(checked).toEqual(['printer', 'message', 'queue', 'windows']);
  expect(trouble()).toMatchObject({ isOver: true, settled: { cause: 'noAnswer' } });
});

test('nothing is asked any more once the screen is left', async () => {
  const { checked, wait, unmount } = await setUp({ printer: found('noAnswer') });
  const before = checked.length;
  unmount();
  await wait(60_000);
  expect(checked).toHaveLength(before);
});

test('the search goes on once the printer says something else', async () => {
  const world: World = { message: found('printerMessage') };
  const { trouble, become, wait } = await setUp(world);
  delete world.message;
  become(card('busy'));
  await wait(0);
  expect(trouble().isOver).toBe(true);
});

test('a repair is made only when asked for, then checked, and can be taken back', async () => {
  const world: World = { queue: found('queuePaused', { queue: 'Office' }) };
  const { trouble, changes, checked, wait } = await setUp(world, (command) => {
    if (command === 'trouble.repair') delete world.queue;
    else world.queue = found('queuePaused', { queue: 'Office' });
    return 'done';
  });
  expect(changes).toEqual([]);
  checked.length = 0;
  act(() => trouble().repair());
  await wait(0);
  expect(changes).toEqual([['trouble.repair', { id: 'one', cause: 'queuePaused', queue: 'Office', document: null }]]);
  expect(checked).toEqual(['queue', 'windows']);
  expect(trouble()).toMatchObject({ isOver: true, canUndo: true });
  act(() => trouble().undo());
  await wait(0);
  expect(trouble()).toMatchObject({ canUndo: false, cause: { cause: 'queuePaused' } });
});

test('several repairs are taken back one after the other, the latest first', async () => {
  const world: World = { queue: found('queuePaused', { queue: 'Office' }) };
  const back = [found('markedOffline', { queue: 'Office' }), found('queuePaused', { queue: 'Office' })];
  const next: (TroubleFinding | undefined)[] = [found('markedOffline', { queue: 'Office' }), found('documentBlocked', { queue: 'Office', document: { number: 4, name: 'a.pdf', sent: 1 } }), undefined];
  const { trouble, changes, wait } = await setUp(world, (command) => {
    // What is taken back stands in the way again.
    world.queue = (command === 'trouble.repair' ? next : back).shift() ?? fine;
    return 'done';
  });
  for (let i = 0; i < 3; i++) {
    act(() => trouble().repair());
    await wait(0);
  }
  expect(trouble()).toMatchObject({ isOver: true, canUndo: true });
  changes.length = 0;
  act(() => trouble().undo());
  await wait(0);
  expect(trouble().canUndo).toBe(true);
  act(() => trouble().undo());
  await wait(0);
  expect(trouble().canUndo).toBe(false);
  expect(changes).toMatchObject([['trouble.undo', { cause: 'markedOffline' }], ['trouble.undo', { cause: 'queuePaused' }]]);
});

test('a repair that comes late is told, and can still be taken back', async () => {
  const world: World = { queue: found('queuePaused', { queue: 'Office' }) };
  const { trouble, wait } = await setUp(world, () => 'late');
  act(() => trouble().repair());
  await wait(0);
  expect(trouble()).toMatchObject({ problem: 'late', cause: { cause: 'queuePaused' }, canUndo: false });
  delete world.queue;
  act(() => trouble().look());
  await wait(0);
  expect(trouble()).toMatchObject({ isOver: true, canUndo: true });
});

test('a repair can be taken back even when something else stands in the way', async () => {
  const world: World = { queue: found('queuePaused', { queue: 'Office' }) };
  const { trouble, wait } = await setUp(world, () => ((world.queue = found('deletionStuck', { queue: 'Office' })), 'done'));
  act(() => trouble().repair());
  await wait(0);
  expect(trouble()).toMatchObject({ cause: { cause: 'deletionStuck' }, canUndo: true });
});

test('the removal of a document is not said to be undoable', async () => {
  const world: World = { queue: found('documentBlocked', { queue: 'Office', document: { number: 4, name: 'a.pdf', sent: 1 } }) };
  const { trouble, wait } = await setUp(world, () => (delete world.queue, 'done'));
  act(() => trouble().repair());
  await wait(0);
  expect(trouble()).toMatchObject({ isOver: true, canUndo: false });
});

test('the documents that wait are counted after the repair, not before', async () => {
  const world: World = { queue: found('documentBlocked', { queue: 'Office', document: { number: 4, name: 'a.pdf', sent: 1 }, others: ['b.pdf'] }) };
  const { trouble, wait } = await setUp(world, () => ((world.queue = { ...fine, others: ['c.pdf', 'd.pdf'] }), 'changed'));
  act(() => trouble().repair());
  await wait(0);
  expect(trouble()).toMatchObject({ isOver: true, settled: { cause: 'documentBlocked', others: ['c.pdf', 'd.pdf'] } });
});

test('what is not looked at after a repair is not said to be repaired', async () => {
  const world: World = { queue: found('queuePaused', { queue: 'Office' }) };
  const { trouble, wait } = await setUp(world, () => ((world.queue = { ...fine, outcome: 'skipped', note: 'unread' }), 'done'));
  act(() => trouble().repair());
  await wait(0);
  expect(trouble()).toMatchObject({ isOver: true, settled: undefined, canUndo: true });
});

test('a refused repair is told, and the cause stays', async () => {
  const { trouble, wait } = await setUp({ queue: found('queuePaused', { queue: 'Office' }) }, () => 'refused');
  act(() => trouble().repair());
  await wait(0);
  expect(trouble()).toMatchObject({ problem: 'refused', isRepairing: false, cause: { cause: 'queuePaused' } });
});

test('a check that fails is told, and is not taken for good news', async () => {
  const { trouble } = await setUp({ message: new BridgeError('error.unexpected') });
  expect(trouble()).toMatchObject({ isOver: false, at: null, failure: { code: 'error.unexpected' } });
});

test('the summary holds the model and the steps, and no name', () => {
  const text = summarize({ name: 'App', version: '1.0' }, card(), { network: fine, queue: found('documentBlocked', { queue: 'Office', document: { number: 4, name: 'Secret.pdf', sent: 1 } }) }, (key) => key);
  expect(text).toContain('App 1.0\nModel 5\n- trouble.step.network');
  expect(text).toContain('trouble.found.documentBlocked');
  expect(text).not.toMatch(/Office|Secret/);
});
