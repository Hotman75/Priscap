import './phone.css';
import { ask, type Welcome } from './computer';
import { action, download, element, link } from './elements';
import { sendAll } from './sending';
import { counted, language, t } from './texts';

const pause = 5000;
const main = document.querySelector('main')!;
const news = document.querySelector('#news')!;

let welcome: Welcome | null = null;
let screen: 'none' | 'home' | 'scan' | 'sending' | 'sent' | 'over' = 'none';
let silences = 0;

function show(title: string, ...content: Node[]): void {
  const heading = element('h1', { tabIndex: -1 }, title);
  const isFirst = screen === 'none';
  main.replaceChildren(heading, ...content);
  // A reader of the screen follows, and the page starts from its top.
  if (!isFirst) heading.focus();
}

function home(): void {
  if (!welcome) return;

  const { scanPages } = welcome;
  const scan = action('scan-line', t('phone.page.scan'), scanPages > 0 ? counted('phone.page.scan', scanPages) : t('phone.page.scan.none'), scans);
  scan.disabled = scanPages === 0;
  show(t('phone.page.ask'),
    action('image', t('phone.page.send'), t('phone.page.send.note'), choose, true),
    scan,
    element('p', { className: 'promise' }, element('strong', {}, t('phone.page.promise')), ' ', t('phone.page.promise.text')));
  screen = 'home';
}

function scans(): void {
  const pages = welcome?.scanPages ?? 0;
  const note = counted('phone.page.pictures', pages);
  show(t('phone.page.scan'),
    element('p', {}, counted('phone.page.pages', pages)),
    download('download', t('phone.page.pdf'), counted('phone.page.pdf', pages), 'scan.pdf', true),
    pages === 1 ? download('image', t('phone.page.pictures'), note, 'scan-1.jpg') : action('image', t('phone.page.pictures'), note, () => pictures(pages)));
  main.prepend(link(t('phone.page.back'), home, 'chevron-left'));
  screen = 'scan';
}

/** One link for each page: a phone rarely accepts several files from one press. */
function pictures(pages: number): void {
  const links = Array.from({ length: pages }, (_, index) =>
    download('download', t('phone.page.picture', { page: String(index + 1) }), 'JPEG', `scan-${index + 1}.jpg`));
  show(t('phone.page.pictures'), ...links);
  main.prepend(link(t('phone.page.back'), scans, 'chevron-left'));
}

function choose(): void {
  const kinds = ['image/jpeg', 'image/png', 'image/webp', 'image/gif', 'image/bmp', 'application/pdf'];
  // An iPhone turns its photos into JPEG by itself, as long as HEIC is not in the list.
  if (/android/i.test(navigator.userAgent)) kinds.push('image/heic', 'image/heif');
  const input = element('input', { type: 'file', multiple: true, accept: kinds.join(',') });
  input.onchange = () => void sendChosen([...(input.files ?? [])]);
  input.click();
}

async function sendChosen(files: readonly File[]): Promise<void> {
  if (files.length === 0 || !welcome) return;

  screen = 'sending';
  await sendAll(files, welcome.largestFile, show, (text) => { news.textContent = text; }, choose);
  screen = 'sent';
}

function over(): void {
  show(t('phone.page.over'), element('p', {}, t('phone.page.over.text')));
  screen = 'over';
}

/** The computer can close the door at any time, and new pages can be scanned. */
async function look(): Promise<void> {
  if (document.visibilityState === 'visible') {
    const before = welcome?.scanPages;
    const answer = await ask();
    silences = answer ? 0 : silences + 1;
    if (answer) {
      welcome = answer;
      document.title = answer.product;
      document.querySelector('#product')!.textContent = answer.product;
      document.querySelector('#computer')!.textContent = answer.computer;
      if (screen === 'none' || screen === 'over' || (screen === 'home' && before !== answer.scanPages)) home();
    } else if (screen !== 'over' && screen !== 'sending' && (silences > 1 || screen === 'none')) {
      // One silence alone can be the Wi-Fi of the phone that wakes up.
      over();
    }
  }

  setTimeout(() => void look(), silences === 1 ? 1000 : pause);
}

document.documentElement.lang = language;
void look();
