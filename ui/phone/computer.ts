export interface Welcome {
  readonly product: string;
  readonly computer: string;
  readonly scanPages: number;
  readonly largestFile: number;
}

export type Refusal = 'canceled' | 'tooLarge' | 'unsupported' | 'damaged' | 'full' | 'lost';

const refusals: Readonly<Record<number, Refusal>> = { 400: 'damaged', 413: 'tooLarge', 415: 'unsupported', 422: 'damaged', 507: 'full' };

/** What the computer says of itself, or null when it no longer answers. */
export async function ask(): Promise<Welcome | null> {
  const patience = new AbortController();
  const timer = setTimeout(() => patience.abort(), 8000);
  try {
    const answer = await fetch('state', { cache: 'no-store', signal: patience.signal });
    return answer.ok ? await answer.json() as Welcome : null;
  } catch {
    return null;
  } finally {
    clearTimeout(timer);
  }
}

/** The end of a long name, with its extension. Whole characters only: half of an emoji cannot be encoded. */
const headerName = (name: string) => [...name].slice(-80).join('').replace(/[\ud800-\udfff]/gu, '_');

/** Sends one file. Gives null once the computer has it, or the reason why it does not. */
export function send(file: File, stop: AbortSignal, onProgress: (part: number) => void): Promise<Refusal | null> {
  return new Promise((resolve) => {
    if (stop.aborted) {
      resolve('canceled');
      return;
    }

    // Not fetch: it does not tell how much has left.
    const request = new XMLHttpRequest();
    const end = (outcome: Refusal | null) => {
      stop.removeEventListener('abort', cancel);
      resolve(outcome);
    };
    const cancel = () => request.abort();
    stop.addEventListener('abort', cancel);
    request.upload.onprogress = (event) => event.lengthComputable && onProgress(event.loaded / event.total);
    request.onload = () => end(request.status === 204 ? null : refusals[request.status] ?? 'lost');
    request.onerror = () => end('lost');
    request.onabort = () => end('canceled');
    request.open('PUT', 'files');
    request.setRequestHeader('X-File-Name', encodeURIComponent(headerName(file.name)));
    request.setRequestHeader('Content-Type', 'application/octet-stream');
    request.send(file);
  });
}
