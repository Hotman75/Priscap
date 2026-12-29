import type { HealthCause, PrinterCard, PrinterHealth, PrinterSupply } from '../../bridge';
import type { TextKey, Translate } from '../../locales/translate';

export interface Wording {
  title: string;
  text: string;
}

const inkNames: Readonly<Record<string, TextKey>> = {
  '#000000': 'supply.black',
  '#00FFFF': 'supply.cyan',
  '#FF00FF': 'supply.magenta',
  '#FFFF00': 'supply.yellow',
};

const inkKey = ({ colors }: Pick<PrinterSupply, 'colors'>): TextKey | undefined =>
  colors.length > 1 ? 'supply.color' : inkNames[colors[0]?.toUpperCase() ?? ''];

export function supplyName(supply: Pick<PrinterSupply, 'name' | 'kind' | 'colors'>, t: Translate): string {
  const key = inkKey(supply);
  if (key) return t(key);
  if (supply.name) return supply.name;
  return t(supply.kind === 'ink' || supply.kind === 'toner' ? `supply.${supply.kind}` : 'supply.other');
}

export const hasSupplyLevel = ({ kind }: PrinterSupply) => kind === 'ink' || kind === 'toner';

/** Almost empty, or empty. */
export const isToReplace = (supply: PrinterSupply) => hasSupplyLevel(supply) && (supply.state === 'low' || supply.state === 'empty');

/** To follow a colon. */
export const supplyNames = (supplies: readonly PrinterSupply[], t: Translate): string =>
  supplies.map((supply) => (inkKey(supply) ? supplyName(supply, t).toLowerCase() : supplyName(supply, t))).join(', ');

/** The most serious cause that stops the printer, if any. */
export const blockingCause = ({ state, causes }: PrinterHealth): HealthCause | undefined =>
  state === 'unreachable' || state === 'checking' ? undefined : causes.find(({ severity }) => severity === 'blocking');

/** What to say of the printer as a whole. It may be ready and still take nothing. */
export const situationOf = ({ state, acceptsJobs }: PrinterHealth) => (state === 'ready' && !acceptsJobs ? 'refusing' : state);

export const needsHelp = (health: PrinterHealth): boolean =>
  blockingCause(health) !== undefined || ['unreachable', 'stopped', 'refusing'].includes(situationOf(health));

/** The cause that the big sentence already tells, or the line under it. */
const mainCause = (health: PrinterHealth): HealthCause | undefined =>
  blockingCause(health) ??
  (situationOf(health) === 'ready' ? health.causes.find(({ severity }) => severity === 'attention') : undefined);

/** An empty tray stops nothing as long as another one has paper. */
function textsOf({ kind, severity, subjects, canContinue }: HealthCause, { trays }: PrinterHealth): [TextKey, TextKey] {
  if (kind === 'paperEmpty' && severity !== 'blocking') {
    const isPhotoTray = subjects.length > 0 && subjects.every((place) => trays[place]?.isForPhotos);
    if (isPhotoTray) return ['cause.photoTrayEmpty', 'cause.photoTrayEmpty.do'];
    if (trays.length > 1) return ['cause.otherTrayEmpty', 'cause.otherTrayEmpty.do'];
  }
  if (kind === 'supplyToConfirm' && canContinue) return ['cause.supplyToConfirm', 'cause.supplyToConfirm.elsewhere'];
  if (kind === 'partWorn' && severity === 'blocking') return ['cause.partWornOut', 'cause.partWornOut.do'];
  return [`cause.${kind}`, `cause.${kind}.do`];
}

const isAboutSupplies = ({ kind }: HealthCause) =>
  kind === 'supplyEmpty' || kind === 'supplyLow' || kind === 'supplyMissing' || kind === 'supplyToConfirm';

export function describeCause(cause: HealthCause, health: PrinterHealth, t: Translate): Wording {
  const [title, advice] = textsOf(cause, health);
  const text = cause.isCertain ? t(advice) : `${t(advice)} ${t('printer.uncertain')}`;
  if (!isAboutSupplies(cause)) return { title: t(title), text };
  const names = supplyNames(cause.subjects.flatMap((place) => health.supplies[place] ?? []), t);
  // Those titles end with a colon, for the names to follow.
  return { title: names ? `${t(title)} ${names}.` : t(title).replace(/\s*:$/, '.'), text };
}

/** What stands in the way of a print. A tray that is empty matters here, even if another one has paper. */
export const describeObstacle = (cause: HealthCause, health: PrinterHealth, t: Translate): Wording =>
  describeCause(cause.kind === 'paperEmpty' ? { ...cause, severity: 'blocking' } : cause, health, t);

/** The big sentence of the home screen, and what to do. */
export function describePrinter({ name, health }: PrinterCard, t: Translate): Wording {
  const blocking = blockingCause(health);
  if (blocking) {
    const wording = describeCause(blocking, health, t);
    // The button is right there.
    return blocking.canContinue ? { ...wording, text: t('cause.supplyToConfirm.here') } : wording;
  }
  const worry = mainCause(health);
  const situation = situationOf(health);
  const text = worry ? describeCause(worry, health, t).title : t(`printer.text.${situation}`);
  return { title: t(`printer.title.${situation}`, { name }), text };
}

export interface Note extends Wording {
  cause: HealthCause;
}

/** The causes to tell besides the big sentence, each one once. */
export function otherNotes(health: PrinterHealth, t: Translate): Note[] {
  if (health.state === 'unreachable') return [];
  const main = mainCause(health);
  const told = new Set(main && [describeCause(main, health, t).title]);
  return health.causes.flatMap((cause) => {
    const wording = describeCause(cause, health, t);
    if (told.has(wording.title)) return [];
    told.add(wording.title);
    return { ...wording, cause };
  });
}

/** The word under the name, in the bar and the menu. */
export function shortStatus(health: PrinterHealth, t: Translate): string {
  const blocking = blockingCause(health);
  if (blocking?.kind === 'paperEmpty') return t('device.needsPaper');
  if (blocking?.kind === 'paperJam') return t('device.paperJam');
  return t(`device.${blocking ? 'stopped' : situationOf(health)}`);
}
