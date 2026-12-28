import type { BridgeError } from '../../bridge';

const aboutPages: ReadonlySet<string> = new Set(['error.pagesNotUnderstood', 'error.noSuchPage', 'error.tooManyPages']);

/** What is to be told next to the pages asked for. */
export const pagesFailureOf = (failure: BridgeError | null) => (failure && aboutPages.has(failure.code) ? failure : null);

/** What is to be told above the preview. */
export const otherFailureOf = (failure: BridgeError | null) => (failure && !aboutPages.has(failure.code) ? failure : null);
