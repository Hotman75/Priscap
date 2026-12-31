import { useEffect, useState } from 'react';
import type { Bridge, PageDesk, SavedDocument, SaveFormat, SaveMeasure, SaveQuality, TextLanguages } from '../../bridge';
import { type Action, useAction } from '../printers/useAction';
import type { PagesDesk } from './usePagesDesk';
import { isRebuilt, needsReading } from './textFormat';
import { useTextLanguages } from './useTextLanguages';

/** Typing or picking quickly measures only once. */
const pause = 300;

export interface SaveChoices {
  name: string;
  format: SaveFormat;
  quality: SaveQuality;
  maximumBytes: number | null;
}

export interface Saving {
  choices: SaveChoices;
  change(part: Partial<SaveChoices>): void;
  folder: string | null;
  chooseFolder(): void;
  /** Null while the pages are measured, and for a web page. */
  measure: SaveMeasure | null;
  /** For the files whose text is read. */
  text: TextLanguages | null;
  saving: Action;
  /** About the folder: picking it, or showing what is in it. */
  browsing: Action;
  save(): void;
  /** Saves in this format, which stays the one picked. */
  saveAs(format: SaveFormat): void;
  /** What was saved, as long as the pages have not changed since. */
  saved: SavedDocument | null;
  showSaved(): void;
}

/** Everything about saving the pages of a desk to a file. */
export function useSaving(bridge: Bridge, desk: PageDesk, { document, settled }: PagesDesk): Saving {
  const [choices, setChoices] = useState<SaveChoices>({ name: '', format: 'pdf', quality: 'standard', maximumBytes: null });
  const [folder, setFolder] = useState<string | null>(null);
  const [measure, setMeasure] = useState<SaveMeasure | null>(null);
  const [saved, setSaved] = useState<SavedDocument | null>(null);
  const saving = useAction();
  const browsing = useAction();
  const { forget } = saving;
  const id = document?.id;
  const name = document?.name;
  const pages = document?.pages;
  const { format, quality, maximumBytes } = choices;
  const text = useTextLanguages(bridge, needsReading(format));
  const readIn = text?.used;

  useEffect(() => {
    forget();
    setSaved(null);
    if (name !== undefined) setChoices((all) => ({ ...all, name }));
    if (id !== undefined) bridge.call('saveFolder.read', {}).then((read) => setFolder(read.name), () => {});
  }, [bridge, id, name, forget]);

  const isEmpty = !pages?.length;
  useEffect(() => {
    setMeasure(null);
    // Rebuilding pages takes seconds each: they are not built just to be weighed.
    if (isEmpty || isRebuilt(format)) return;
    const abort = new AbortController();
    const timer = setTimeout(() => {
      // Without a size, saving still works.
      bridge.call('pages.measure', { desk, name: 'x', format, quality, maximumBytes }, abort.signal).then(
        (next) => {
          if (!abort.signal.aborted) setMeasure(next);
        },
        () => {},
      );
    }, pause);
    return () => {
      clearTimeout(timer);
      abort.abort();
    };
  }, [bridge, desk, pages, isEmpty, format, quality, maximumBytes, readIn]);

  const save = (what: SaveChoices) => {
    if (saving.isRunning) return;
    void saving.run(async () => {
      await settled();
      setSaved(await bridge.call('pages.save', { desk, ...what, name: what.name.trim() }));
    });
  };

  return {
    choices,
    change: (part) => setChoices((all) => ({ ...all, ...part })),
    folder,
    chooseFolder: () => void browsing.run(async () => setFolder((await bridge.call('saveFolder.choose', {})).name)),
    measure,
    text,
    saving,
    browsing,
    save: () => save(choices),
    saveAs: (format) => {
      setChoices((all) => ({ ...all, format }));
      save({ ...choices, format });
    },
    saved: document?.isSaved ? saved : null,
    showSaved: () => void browsing.run(() => bridge.call('pages.showSaved', {})),
  };
}
