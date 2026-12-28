import type { Commands, ErrorCode, Events } from './contract.generated';
import type { Transport } from './transport';

/** A failure of the core: a message key and its parameters. */
export class BridgeError extends Error {
  readonly code: ErrorCode;
  readonly parameters: Readonly<Record<string, string>>;

  constructor(code: ErrorCode, parameters: Readonly<Record<string, string>> = {}) {
    super(code);
    this.name = 'BridgeError';
    this.code = code;
    this.parameters = parameters;
  }
}

type Incoming =
  | { kind: 'response'; id: number; ok: true; data: unknown }
  | { kind: 'response'; id: number; ok: false; error: { code: ErrorCode; parameters: Record<string, string> } }
  | { kind: 'event'; name: keyof Events; data: unknown };

interface Pending {
  resolve(value: unknown): void;
  reject(error: unknown): void;
}

export interface Bridge {
  call<N extends keyof Commands>(
    name: N,
    request: Commands[N]['request'],
    signal?: AbortSignal,
  ): Promise<Commands[N]['response']>;
  /** Hands over dropped files. @returns what to call `documents.openDropped` with. */
  handOver(files: readonly File[]): string;
  /** @returns a function that stops listening. */
  on<N extends keyof Events>(name: N, listener: (data: Events[N]) => void): () => void;
}

/** After a reload, an answer meant for the previous page must not reach a new command. */
const randomStart = () => crypto.getRandomValues(new Uint32Array(1))[0]! >>> 2;

export function createBridge(transport: Transport, firstId = randomStart()): Bridge {
  const pending = new Map<number, Pending>();
  const listeners = new Map<string, Set<(data: never) => void>>();
  let nextId = firstId;

  transport.listen((message) => {
    const incoming = message as Incoming;
    if (incoming.kind === 'event') {
      listeners.get(incoming.name)?.forEach((listener) => listener(incoming.data as never));
      return;
    }
    const waiting = pending.get(incoming.id);
    pending.delete(incoming.id);
    if (incoming.ok) waiting?.resolve(incoming.data);
    else waiting?.reject(new BridgeError(incoming.error.code, incoming.error.parameters));
  });

  return {
    call(name, request, signal) {
      if (signal?.aborted) return Promise.reject(new BridgeError('error.canceled'));
      const id = nextId++;
      return new Promise((resolve, reject) => {
        // The core always answers, even to a cancelled command.
        const cancel = () => transport.send({ kind: 'cancel', id });
        const settle = () => signal?.removeEventListener('abort', cancel);
        pending.set(id, {
          resolve: (value) => (settle(), resolve(value as never)),
          reject: (error) => (settle(), reject(error)),
        });
        signal?.addEventListener('abort', cancel, { once: true });
        transport.send({ kind: 'request', id, name, data: request });
      });
    },
    handOver(files) {
      const token = crypto.randomUUID();
      try {
        transport.sendFiles(token, files);
      } catch {
        // The web view refuses a file that has no place on the disk.
        throw new BridgeError('error.documentNotOnDisk');
      }
      return token;
    },
    on(name, listener) {
      const set = listeners.get(name) ?? new Set();
      listeners.set(name, set.add(listener));
      return () => void set.delete(listener);
    },
  };
}
