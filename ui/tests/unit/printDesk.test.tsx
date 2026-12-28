import { act, cleanup, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { usePrintDesk } from '../../app/print/usePrintDesk';
import type { Bridge, InkSavingChoice } from '../../bridge';
import { BridgeError } from '../../bridge/client';
import { fakePrinting } from '../../bridge/fakePrinting';

beforeEach(() => void vi.useFakeTimers());
afterEach(() => (cleanup(), vi.useRealTimers()));

const pass = (time: number) => act(() => vi.advanceTimersByTimeAsync(time));

async function setUp(scenario: string | null = null, startDelay = 0) {
  let tell: (data: unknown) => void = () => {};
  const handlers = fakePrinting(scenario, new Map(), (_, data) => tell(data)) as unknown as Record<string, (request: unknown) => unknown>;
  const call = vi.fn(async (name: string, request: unknown, signal?: AbortSignal) => {
    if (name === 'print.start' && startDelay) await new Promise((done) => setTimeout(done, startDelay));
    if (signal?.aborted) throw new BridgeError('error.canceled');
    return handlers[name]!(request);
  });
  const bridge = { call, on: (_: string, listener: typeof tell) => ((tell = listener), () => {}), handOver: () => 'none' } as unknown as Bridge;
  const { result, rerender } = renderHook((inkSaving: InkSavingChoice) => usePrintDesk(bridge, 'one', inkSaving), { initialProps: 'none' });
  act(() => result.current.file.choose());
  // Opened, then asked about, then previewed: each follows from the one before.
  for (let i = 0; i < 5; i++) await pass(200);
  return { prefer: (inkSaving: InkSavingChoice) => rerender(inkSaving), desk: () => result.current, call, asked: (name: string) => call.mock.calls.filter(([each]) => each === name) };
}

test('a document is previewed with the usual settings', async () => {
  const { desk } = await setUp();
  expect(desk().file.document?.name).toBe('Report.pdf');
  expect(desk().preview).toMatchObject({ isCurrent: true, failure: null, preview: { pageCount: 4 } });
});

test('the ink wanted for every print is where each one starts', async () => {
  const { desk, prefer } = await setUp();
  act(() => desk().settings.change({ quality: 'draft' }));
  prefer('balanced');
  expect(desk().settings.offer?.defaults.inkSaving).toBe('balanced');
  expect(desk().settings.choices).toMatchObject({ inkSaving: 'balanced', quality: 'draft' });
  act(() => desk().settings.change({ inkSaving: 'none' }));
  expect(desk().settings.choices?.inkSaving).toBe('none');
  // A wish for one print outlives a change of the usual, and ends with its document.
  prefer('strong');
  expect(desk().settings.choices?.inkSaving).toBe('none');
  act(() => desk().file.choose());
  for (let i = 0; i < 5; i++) await pass(200);
  expect(desk().settings.choices?.inkSaving).toBe('strong');
  await pass(200);
});

test('quick changes ask for one preview, and the last one stays in sight', async () => {
  const { desk, asked } = await setUp();
  for (const pages of ['1', '1-', '1-2']) act(() => desk().settings.change({ pages }));
  expect(desk().preview).toMatchObject({ isCurrent: false, preview: { pageCount: 4 } });
  await pass(200);
  expect(asked('print.preview')).toHaveLength(2);
  expect(desk().preview.preview?.pageCount).toBe(2);
});

test('choices that cannot be printed never leave', async () => {
  const { desk, asked } = await setUp();
  act(() => desk().settings.change({ pages: '9' }));
  await pass(200);
  expect(desk().preview.failure).toBeInstanceOf(BridgeError);
  act(() => desk().start(false));
  await pass(10);
  expect(asked('print.start')).toHaveLength(0);
});

test('nothing leaves before the preview of the latest choices', async () => {
  const { desk, asked } = await setUp();
  act(() => desk().settings.change({ copies: 2 }));
  act(() => desk().start(false));
  await pass(10);
  expect(asked('print.start')).toHaveLength(0);
  await pass(200);
  act(() => desk().start(false));
  await pass(10);
  expect(asked('print.start')[0]![1]).toMatchObject({ print: { choices: { copies: 2 } } });
});

test('a warning goes away with the choices it was about', async () => {
  const { desk } = await setUp('noPaper');
  act(() => desk().start(false));
  await pass(10);
  expect(desk().warning?.isStarted).toBe(false);
  act(() => desk().settings.change({ copies: 2 }));
  expect(desk().warning).toBeNull();
});

test('a new document takes the place of a print that has ended', async () => {
  const { desk } = await setUp();
  act(() => desk().start(false));
  await pass(5000);
  expect(desk().run?.stage).toBe('completed');
  act(() => desk().file.choose());
  await pass(500);
  expect(desk().run).toBeNull();
});

test('choices changed while the printer is asked keep the old ones from leaving', async () => {
  const { desk } = await setUp(null, 1000);
  act(() => desk().start(false));
  await pass(100);
  act(() => desk().settings.change({ copies: 2 }));
  await pass(3000);
  expect(desk().run).toBeNull();
  expect(desk().warning).toBeNull();
  expect(desk().starting).toMatchObject({ isRunning: false, failure: null });
});

test('the pages and the copies are those of one document, the rest stays', async () => {
  const { desk } = await setUp();
  act(() => desk().settings.change({ pages: '1-2', copies: 3, pagesPerSheet: 2 }));
  act(() => desk().file.choose());
  await pass(500);
  expect(desk().settings.choices).toMatchObject({ pages: '', copies: 1, pagesPerSheet: 2 });
});

test('a document opened during a print is not the printed one', async () => {
  const { desk } = await setUp('sending');
  act(() => desk().start(false));
  await pass(10);
  expect(desk().isPrinted).toBe(true);
  act(() => desk().file.choose());
  await pass(500);
  expect(desk().run).not.toBeNull();
  expect(desk().isPrinted).toBe(false);
});

test('only the first of several files is opened, and it is said', async () => {
  const { desk } = await setUp();
  expect(desk().file.isOnlyFirst).toBe(false);
  act(() => desk().file.drop([new File([], 'a.pdf'), new File([], 'b.pdf')]));
  await pass(500);
  expect(desk().file.isOnlyFirst).toBe(true);
});
