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
  const listeners = new Map<string, (data: unknown) => void>();
  const dropped = new Map<string, string>();
  const handlers = fakePrinting(scenario, dropped, (event, data) => listeners.get(event)?.(data)) as unknown as Record<string, (request: unknown) => unknown>;
  const call = vi.fn(async (name: string, request: unknown, signal?: AbortSignal) => {
    if (name === 'print.start' && startDelay) await new Promise((done) => setTimeout(done, startDelay));
    if (signal?.aborted) throw new BridgeError('error.canceled');
    return handlers[name]!(request);
  });
  const bridge = { call, on: (event: string, listener: (data: unknown) => void) => (listeners.set(event, listener), () => {}), handOver: ([file]: File[]) => (dropped.set(file!.name, file!.name), file!.name) } as unknown as Bridge;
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


const files = (...names: string[]) => names.map((name) => new File([], name));
const settle = async () => {
  for (let i = 0; i < 8; i++) await pass(200);
};
type Desk = Awaited<ReturnType<typeof setUp>>['desk'];
const names = (desk: Desk) => desk().file.parts.map(({ name }) => name);

test('files dropped together are printed as one document', async () => {
  const { desk, asked } = await setUp();
  act(() => desk().drop(files('Report.pdf', 'Ticket.pdf', 'Letter.pdf')));
  await settle();
  expect(names(desk)).toEqual(['Report.pdf', 'Ticket.pdf', 'Letter.pdf']);
  expect(desk().file.document?.pageCount).toBe(7);
  expect(desk().preview.preview?.pageCount).toBe(7);
  // The one that was open before is closed, the parts are not.
  expect(asked('documents.close')).toHaveLength(1);
});

test('a document joins the others without losing the copies, and new ones start afresh', async () => {
  const { desk } = await setUp();
  act(() => desk().settings.change({ copies: 3, pages: '1' }));
  act(() => desk().file.add());
  await settle();
  expect(names(desk)).toEqual(['Report.pdf', 'Report.pdf']);
  expect(desk().settings.choices).toMatchObject({ copies: 3, pages: '' });
  act(() => desk().drop(files('Ticket.pdf')));
  await settle();
  expect(names(desk)).toHaveLength(3);
  act(() => desk().file.choose());
  await settle();
  expect(names(desk)).toEqual(['Report.pdf']);
  expect(desk().settings.choices?.copies).toBe(1);
});

test('taking documents out leaves the last one alone, and closes what is not used', async () => {
  const { desk, asked } = await setUp();
  act(() => desk().drop(files('Ticket.pdf', 'Letter.pdf')));
  await settle();
  const [ticket, letter] = desk().file.parts;
  act(() => desk().file.remove(ticket!.id));
  await settle();
  expect(desk().file.document).toEqual(letter);
  // The first report, the joined document and the ticket.
  expect(asked('documents.close')).toHaveLength(3);
});

test('a file that cannot be opened is left out of several and named', async () => {
  const { desk, call } = await setUp();
  const answer = call.getMockImplementation()!;
  call.mockImplementation(async (name, request, signal) => {
    if (name === 'documents.openDropped' && (request as { token: string }).token === 'Bad.pdf') throw new BridgeError('error.documentUnreadable');
    return answer(name, request, signal);
  });
  act(() => desk().drop(files('Ticket.pdf', 'Bad.pdf', 'Letter.pdf')));
  await settle();
  expect(names(desk)).toEqual(['Ticket.pdf', 'Letter.pdf']);
  expect(desk().file.skipped).toEqual(['Bad.pdf']);
  act(() => desk().file.choose());
  await settle();
  act(() => desk().drop(files('Bad.pdf')));
  await settle();
  expect(desk().file.opening.failure).not.toBeNull();
  expect(names(desk)).toEqual(['Report.pdf']);
});

test('a protected file among several is unlocked or left out, and the others follow', async () => {
  const { desk } = await setUp();
  act(() => desk().drop(files('Ticket.pdf', 'Locked.pdf', 'Letter.pdf')));
  await settle();
  expect(desk().file.locked).toMatchObject({ name: 'Locked.pdf', isOneOfMany: true });
  act(() => desk().file.unlock('wrong'));
  await settle();
  expect(desk().file.opening.failure).not.toBeNull();
  expect(desk().file.locked).not.toBeNull();
  act(() => desk().file.unlock('open'));
  await settle();
  expect(desk().file.locked).toBeNull();
  expect(names(desk)).toEqual(['Ticket.pdf', 'Locked.pdf', 'Letter.pdf']);

  act(() => desk().file.choose());
  await settle();
  act(() => desk().drop(files('Ticket.pdf', 'Locked.pdf', 'Letter.pdf')));
  await settle();
  act(() => desk().file.close());
  await settle();
  expect(names(desk)).toEqual(['Ticket.pdf', 'Letter.pdf']);
});

test('no more than fifty documents are printed together, and it is said', async () => {
  const { desk } = await setUp();
  act(() => desk().drop(files(...Array.from({ length: 52 }, (_, i) => `${i}.pdf`))));
  for (let i = 0; i < 12; i++) await settle();
  expect(names(desk)).toHaveLength(50);
  expect(desk().file.isFull).toBe(true);
});

test('what was being opened is dropped once everything is closed', async () => {
  const { desk } = await setUp();
  act(() => desk().drop(files('Ticket.pdf', 'Letter.pdf')));
  act(() => desk().file.close());
  await settle();
  expect(desk().file.document).toBeNull();
  expect(names(desk)).toEqual([]);
});

/** Makes `Bad.pdf` unreadable, and every opening as slow as asked. */
const spoil = ({ call }: Awaited<ReturnType<typeof setUp>>, delay = 0) => {
  const answer = call.getMockImplementation()!;
  call.mockImplementation(async (name, request, signal) => {
    if (delay && /^documents\.(open|unlock|join)/.test(name)) await new Promise((done) => setTimeout(done, delay));
    if (name === 'documents.openDropped' && (request as { token: string }).token.startsWith('Bad')) throw new BridgeError('error.documentUnreadable');
    return answer(name, request, signal);
  });
};
/** How many documents the core still holds. */
const held = async ({ call, asked }: Awaited<ReturnType<typeof setUp>>) => {
  const ids = new Set<string>();
  for (let i = 0; i < call.mock.calls.length; i++) {
    const made = (await call.mock.results[i]!.value.catch(() => null)) as { id?: string; document?: { id: string } | null } | null;
    if (/^documents\.(choose|open|unlock|join)/.test(call.mock.calls[i]![0])) ids.add(made?.document?.id ?? made?.id ?? '');
  }
  ids.delete('');
  for (const [, request] of asked('documents.close')) ids.delete((request as { id: string }).id);
  return ids.size;
};

test('when none of several files opens, they are named', async () => {
  const context = await setUp();
  const { desk } = context;
  spoil(context);
  act(() => desk().file.close());
  act(() => desk().drop(files('Bad.pdf', 'Locked.pdf')));
  await settle();
  expect(desk().file.locked).not.toBeNull();
  act(() => desk().file.close());
  await settle();
  expect(desk().file).toMatchObject({ locked: null, document: null, skipped: ['Bad.pdf'] });
  act(() => desk().drop(files('Ticket.pdf')));
  await settle();
  expect(desk().file.skipped).toEqual([]);
});

test('files dropped while a password is wanted join the ones that wait', async () => {
  const context = await setUp();
  const { desk } = context;
  act(() => desk().drop(files('Ticket.pdf', 'Locked.pdf')));
  await settle();
  act(() => desk().drop(files('Letter.pdf')));
  await settle();
  expect(desk().file.locked?.name).toBe('Locked.pdf');
  act(() => desk().file.unlock('open'));
  await settle();
  expect(names(desk)).toEqual(['Ticket.pdf', 'Locked.pdf', 'Letter.pdf']);
  // The three and the whole.
  expect(await held(context)).toBe(4);
});

test('another document takes the place of several that wait for a password', async () => {
  const context = await setUp();
  const { desk } = context;
  act(() => desk().drop(files('Ticket.pdf', 'Locked.pdf')));
  await settle();
  act(() => desk().file.choose());
  await settle();
  expect(desk().file.locked).toBeNull();
  expect(names(desk)).toEqual(['Report.pdf']);
  expect(await held(context)).toBe(1);
});

test('files dropped while others open are not lost, and nothing prints meanwhile', async () => {
  const context = await setUp();
  const { desk, asked } = context;
  spoil(context, 300);
  act(() => desk().drop(files('Ticket.pdf')));
  await pass(100);
  expect(desk().file.opening.isRunning).toBe(true);
  act(() => desk().start(false));
  act(() => desk().drop(files('Bad.pdf', 'Letter.pdf')));
  // While the first ones are put together.
  await pass(900);
  act(() => desk().drop(files('Last.pdf')));
  await settle();
  await settle();
  expect(asked('print.start')).toHaveLength(0);
  expect(names(desk)).toEqual(['Ticket.pdf', 'Letter.pdf', 'Last.pdf']);
  expect(desk().file.skipped).toEqual(['Bad.pdf']);
  expect(await held(context)).toBe(4);
});

test('a file left out while it is being unlocked stays out', async () => {
  const context = await setUp();
  const { desk } = context;
  act(() => desk().drop(files('Ticket.pdf', 'Locked.pdf', 'Letter.pdf')));
  await settle();
  spoil(context, 300);
  act(() => desk().file.unlock('open'));
  await pass(100);
  act(() => desk().file.close());
  await settle();
  await settle();
  expect(names(desk)).toEqual(['Ticket.pdf', 'Letter.pdf']);
  expect(await held(context)).toBe(3);
});

test('files dropped on a full list are refused aloud', async () => {
  const { desk } = await setUp();
  act(() => desk().drop(files(...Array.from({ length: 50 }, (_, i) => `${i}.pdf`))));
  for (let i = 0; i < 12; i++) await settle();
  expect(desk().file.isFull).toBe(false);
  act(() => desk().drop(files('More.pdf')));
  await settle();
  expect(names(desk)).toHaveLength(50);
  expect(desk().file.isFull).toBe(true);
});

test('files dropped right after closing everything are opened', async () => {
  const context = await setUp();
  const { desk } = context;
  spoil(context, 300);
  act(() => desk().drop(files('Ticket.pdf', 'Letter.pdf')));
  await pass(100);
  act(() => desk().file.close());
  act(() => desk().drop(files('Last.pdf')));
  await settle();
  expect(names(desk)).toEqual(['Last.pdf']);
  expect(await held(context)).toBe(1);
});

test('once unlocked, a file is not asked about while the others open', async () => {
  const context = await setUp();
  const { desk } = context;
  act(() => desk().drop(files('Locked.pdf', 'Ticket.pdf', 'Letter.pdf')));
  await settle();
  spoil(context, 300);
  act(() => desk().file.unlock('open'));
  await pass(400);
  expect(desk().file).toMatchObject({ locked: null, opening: { isRunning: true } });
  await settle();
  expect(names(desk)).toEqual(['Locked.pdf', 'Ticket.pdf', 'Letter.pdf']);
});

test('files that fail while a password is wanted stay named', async () => {
  const context = await setUp();
  const { desk } = context;
  spoil(context);
  act(() => desk().drop(files('Locked.pdf')));
  await settle();
  act(() => desk().drop(files('Bad.pdf', 'Bad too.pdf')));
  await settle();
  expect(desk().file).toMatchObject({ locked: { name: 'Locked.pdf' }, skipped: ['Bad.pdf', 'Bad too.pdf'] });
  act(() => desk().file.unlock('open'));
  await settle();
  expect(names(desk)).toEqual(['Locked.pdf']);
  expect(desk().file.skipped).toEqual(['Bad.pdf', 'Bad too.pdf']);
});

test('giving up on a password does not hide the failure of another file', async () => {
  const context = await setUp();
  const { desk } = context;
  spoil(context, 300);
  act(() => desk().drop(files('Locked.pdf')));
  await settle();
  act(() => desk().drop(files('Bad.pdf')));
  await pass(100);
  act(() => desk().file.close());
  await settle();
  expect(desk().file.locked).toBeNull();
  expect(desk().file.opening.failure).not.toBeNull();
});

test('a scan that cannot be opened is said even when the locked file that came with it is left out', async () => {
  const context = await setUp();
  const { desk } = context;
  act(() => desk().file.take(async () => {
    await new Promise((done) => setTimeout(done, 300));
    throw new BridgeError('error.documentUnreadable');
  }));
  await pass(100);
  act(() => desk().drop(files('Locked.pdf')));
  await settle();
  expect(desk().file.locked).not.toBeNull();
  act(() => desk().file.close());
  await settle();
  expect(desk().file.locked).toBeNull();
  expect(desk().file.opening.failure).not.toBeNull();
});

test('files given up while they are put together leave nothing behind', async () => {
  const context = await setUp();
  const { desk, call } = context;
  spoil(context);
  const answer = call.getMockImplementation()!;
  call.mockImplementation(async (name, request, signal) => {
    if (name !== 'documents.join') return answer(name, request, signal);
    await new Promise((done) => setTimeout(done, 300));
    throw new BridgeError('error.documentUnreadable');
  });
  act(() => desk().drop(files('Bad.pdf', 'Ticket.pdf', 'Letter.pdf')));
  await pass(100);
  act(() => desk().file.close());
  await settle();
  expect(desk().file.skipped).toEqual([]);
  expect(desk().file.opening.failure).toBeNull();
});

test('a file that failed beside a locked one is named when another document takes their place', async () => {
  const context = await setUp();
  const { desk } = context;
  spoil(context);
  act(() => desk().drop(files('Bad.pdf', 'Locked.pdf')));
  await settle();
  expect(desk().file.locked).not.toBeNull();
  act(() => desk().file.choose());
  await settle();
  expect(desk().file.locked).toBeNull();
  expect(names(desk)).toEqual(['Report.pdf']);
  expect(desk().file.skipped).toEqual(['Bad.pdf']);
});

test('files that failed stay named when the others cannot be put together', async () => {
  const context = await setUp();
  const { desk, call } = context;
  spoil(context);
  const answer = call.getMockImplementation()!;
  call.mockImplementation(async (name, request, signal) => {
    if (name === 'documents.join') throw new BridgeError('error.documentUnreadable');
    return answer(name, request, signal);
  });
  act(() => desk().drop(files('Bad.pdf', 'Ticket.pdf', 'Letter.pdf')));
  await settle();
  expect(desk().file.skipped).toEqual(['Bad.pdf']);
  expect(desk().file.opening.failure).not.toBeNull();
});

test('a scan that cannot be opened is said even when a dropped file opens', async () => {
  const context = await setUp();
  const { desk } = context;
  act(() => desk().file.take(async () => {
    await new Promise((done) => setTimeout(done, 300));
    throw new BridgeError('error.documentUnreadable');
  }));
  await pass(100);
  act(() => desk().drop(files('Ticket.pdf')));
  await settle();
  expect(names(desk)).toEqual(['Ticket.pdf']);
  expect(desk().file.opening.failure).not.toBeNull();
});

test('the gain of saving ink is that of the sheet in sight', async () => {
  const { desk, asked } = await setUp();
  expect(desk().inkGain).toBeNull();
  expect(asked('print.inkGain')).toHaveLength(0);

  act(() => desk().settings.change({ inkSaving: 'strong' }));
  // It stays in sight while the preview is made, instead of coming and going.
  await pass(0);
  expect(desk().inkGain).toBe('measuring');
  await pass(200);
  await pass(250);
  expect(desk().inkGain).toBe(41);
  act(() => desk().showSheet(1));
  expect(desk().inkGain).toBe('measuring');
  await pass(250);
  expect(desk()).toMatchObject({ sheet: 1, inkGain: 0 });

  // One sheet is left: it takes the place of the second.
  act(() => desk().settings.change({ pages: '1' }));
  await pass(200);
  await pass(250);
  expect(desk()).toMatchObject({ sheet: 0, inkGain: 41 });

  // The print hides the settings: no more estimates.
  const count = asked('print.inkGain').length;
  act(() => desk().start(false));
  await pass(0);
  expect(desk().run).not.toBeNull();
  expect(desk().inkGain).toBeNull();
  await pass(400);
  expect(asked('print.inkGain')).toHaveLength(count);
});
