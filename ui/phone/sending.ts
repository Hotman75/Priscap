import { type Refusal, send } from './computer';
import { action, element, icon, link } from './elements';
import { counted, megabytes, t } from './texts';

interface Line {
  readonly row: HTMLLIElement;
  readonly note: HTMLElement;
}

const iconOf = (file: File) => icon(file.type === 'application/pdf' || /\.pdf$/i.test(file.name) ? 'file-text' : 'image');

/** Sends the files one after the other, and says where each of them is. */
export async function sendAll(
  files: readonly File[], largest: number, show: (title: string, ...content: Node[]) => void, say: (text: string) => void, onMore: () => void,
): Promise<void> {
  const stop = new AbortController();
  const lines = files.map((file): Line => {
    const note = element('small', {}, t('phone.page.next'));
    return { note, row: element('li', {}, iconOf(file), element('span', {}, file.name, note)) };
  });
  const list = element('ul', {}, ...lines.map((line) => line.row));
  show(counted('phone.page.sending', files.length), list, element('p', {}, t('phone.page.stay')),
    link(t('phone.page.cancel'), () => stop.abort()));

  let arrived = 0;
  for (const [index, file] of files.entries()) {
    const line = lines[index]!;
    const refusal = file.size > largest && !stop.signal.aborted ? 'tooLarge' : await sendOne(file, line, stop.signal);
    if (refusal === null) arrived += 1;
    settle(line, refusal, largest);
  }

  const title = arrived === files.length ? t('phone.page.done') : t(arrived === 0 ? 'phone.page.nothing' : 'phone.page.partly');
  const next = element('p', { className: 'next' }, icon('printer'), element('span', {}, t('phone.page.done.text')));
  show(title, ...(arrived > 0 ? [next] : []), list, action('plus', t('phone.page.more'), t('phone.page.more.note'), onMore));
  say(title);
}

async function sendOne(file: File, line: Line, stop: AbortSignal): Promise<Refusal | null> {
  const bar = element('progress', { max: 100, value: 0, ariaLabel: file.name });
  const words = document.createTextNode('');
  const progress = (part: number) => {
    // The last bytes have left, but the computer still has to open the file.
    const percent = Math.floor(part * 100);
    words.data = percent < 100 ? t('phone.page.progress', { percent: String(percent) }) : t('phone.page.checking');
    bar.value = percent;
  };
  progress(0);
  line.note.replaceChildren(words, bar);
  return send(file, stop, progress);
}

function settle(line: Line, refusal: Refusal | null, largest: number): void {
  line.note.textContent = refusal === null ? t('phone.page.arrived') : t(`phone.page.${refusal}`, { size: megabytes(largest) });
  line.row.className = refusal === null ? 'arrived' : 'refused';
  line.row.append(icon(refusal === null ? 'check' : 'circle-exclamation-point'));
}
