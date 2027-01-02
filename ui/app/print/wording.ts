import type { PaperSize, PrintSettingKind } from '../../bridge';
import type { TextKey, Translate } from '../../locales/translate';
import { isPhotoSize } from './choices';

const paperNames: Readonly<Record<string, string>> = { letter: 'Letter', legal: 'Legal', executive: 'Executive', invoice: 'Statement', ledger: 'Tabloid' };
const envelopes = /^(dl|c\d+|chou\d*|number-\d+|monarch|personal|a2)$/;

const rounded = (length: number) => String(Math.round(length));

/** The names of sizes follow PWG 5101.1: class_name_dimensions. */
export function paperName(paper: PaperSize, t: Translate): string {
  const name = paper.id.split('_')[1] ?? '';
  const size = `${rounded(paper.width)} × ${rounded(paper.height)} mm`;
  if (isPhotoSize(paper)) return t('paper.photo', { size: '10 × 15 cm' });
  if (envelopes.test(name)) return t('paper.envelope', { size: /^(dl|c\d+)$/.test(name) ? name.toUpperCase() : size });
  if (/^[ab]\d+$/.test(name)) return paper.id.startsWith('jis_') ? `JIS ${name.toUpperCase()}` : name.toUpperCase();
  return paperNames[name] ?? size;
}

const paperTypes: Readonly<Record<string, TextKey>> = {
  stationery: 'paperType.plain',
  auto: 'paperType.automatic',
  photographic: 'paperType.photo',
  'photographic-glossy': 'paperType.photoGlossy',
  'photographic-high-gloss': 'paperType.photoGlossy',
  'photographic-matte': 'paperType.photoMatte',
  'photographic-satin': 'paperType.photoSatin',
  'photographic-semi-gloss': 'paperType.photoSatin',
  'brochure-glossy': 'paperType.brochureGlossy',
  'brochure-matte': 'paperType.brochureMatte',
  envelope: 'paperType.envelope',
  labels: 'paperType.labels',
  cardstock: 'paperType.cardstock',
  'stationery-letterhead': 'paperType.letterhead',
  'stationery-recycled': 'paperType.recycled',
  transparency: 'paperType.transparency',
};

/** A name that we do not know, without its vendor and made readable. */
function readable(id: string): string {
  const words = id.replace(/^(?:[a-z]+\.)+/, '').replace(/[-_]+/g, ' ').trim();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

export function paperTypeName(id: string, t: Translate): string {
  const key = paperTypes[id.replace(/^(?:[a-z]+\.)+/, '')];
  return key ? t(key) : readable(id);
}

const trays: Readonly<Record<string, TextKey>> = {
  main: 'tray.main', photo: 'tray.photo', manual: 'tray.manual', top: 'tray.top', middle: 'tray.middle', bottom: 'tray.bottom',
  rear: 'tray.rear', envelope: 'tray.envelope', 'by-pass-tray': 'tray.byPass', side: 'tray.side',
};

export function trayName(id: string, t: Translate): string {
  const number = /^tray-(\d+)$/.exec(id)?.[1];
  if (number) return t('tray.numbered', { number });
  const key = trays[id];
  return key ? t(key) : readable(id);
}

export const settingNames = (kinds: readonly PrintSettingKind[], t: Translate) => kinds.map((kind) => t(`print.setting.${kind}`)).join(', ');

export const counted = (what: 'cartridges.atLeast' | 'cleaned.points' | 'correct.count' | 'costs.plan.missing' | 'costs.plan.tooSmall' | 'ink.cost.pages' | 'ink.prints.unmeasured' | 'ink.watching.left' | 'phone.prepare' | 'phone.received' | 'print.pageCount' | 'print.sideCount' | 'print.sheetCount' | 'scan.kept' | 'scan.keep' | 'pages.tidied' | 'refills.left' | 'refills.pages' | 'refills.since' | 'scan.discard.text' | 'unfinished.text' | 'copy.discard.text', count: number, t: Translate, written = String(count)) =>
  t(`${what}.${count === 1 ? 'one' : 'other'}`, { count: written });
