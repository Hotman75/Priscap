import { Copy } from 'lucide-react';
import { useEffect, useState } from 'react';
import type { PrinterCard, SupplyReferences, SupplyToBuy } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import type { Translate } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';
import { usePrinters } from '../printers/printers';
import { isToReplace, supplyName, supplyNames } from '../printers/wording';

const shownFor = 3000;

/** Each reference goes with its cartridge, unless there is only one: the wrong one would be bought. */
const linesOf = (supplies: readonly SupplyToBuy[], t: Translate) =>
  supplies.flatMap(({ supply, reference }) => (reference ? t('ink.plan.each', { name: supplyName(supply, t), reference }) : []));

function textOf({ toBuy, hasAnswered }: SupplyReferences, t: Translate): string {
  const missing = toBuy.filter(({ reference }) => !reference);
  const several = toBuy.length > 1 ? 'other' : 'one';
  const [first] = toBuy;
  const known = first?.reference && several === 'one' ? [t('ink.plan.ask', { reference: first.reference })] : linesOf(toBuy, t).map((line) => `${line}.`);
  if (missing.length === 0) return known.join(' ');
  if (!hasAnswered) return [...known, t(`ink.plan.unread.${several}`)].join(' ');
  const unknown = known.length > 0 ? t('ink.plan.unknown.some', { names: supplyNames(missing.map(({ supply }) => supply), t) }) : t(`ink.plan.unknown.${several}`);
  return [...known, unknown].join(' ');
}

/** What to buy before a cartridge runs out. Nothing is said as long as the printer did not answer: the text would change under the eyes. */
export function PlanCartridge({ printer }: { printer: PrinterCard }) {
  const { t } = usePreferences();
  const { bridge } = usePrinters();
  const [read, setRead] = useState<SupplyReferences>();
  const [attempt, setAttempt] = useState(0);
  const [copy, setCopy] = useState<'done' | 'failed'>();
  const { id } = printer;
  // Read again when another cartridge gets low, not at each reading of the levels.
  const key = printer.health.supplies
    .filter(isToReplace)
    .map(({ name, colors }) => `${name}${colors.join('')}`)
    .join('|');

  useEffect(() => {
    setRead(undefined);
    setCopy(undefined);
  }, [bridge, id, key]);

  useEffect(() => {
    if (!key) return;
    let isShown = true;
    bridge.call('printers.supplyReferences', { id }).then(
      (answer) => isShown && setRead(answer),
      // The printer was removed, or the app is closing: there is nothing to add.
      () => {},
    );
    return () => void (isShown = false);
  }, [bridge, id, key, attempt]);

  useEffect(() => {
    if (copy !== 'done') return;
    const timer = setTimeout(() => setCopy(undefined), shownFor);
    return () => clearTimeout(timer);
  }, [copy]);

  if (!key || !read || read.toBuy.length === 0) return null;
  const { toBuy, hasAnswered } = read;
  const references = toBuy.flatMap(({ reference }) => reference ?? []);
  const copied = toBuy.length === 1 ? references.join() : linesOf(toBuy, t).join(', ');
  const put = () =>
    navigator.clipboard.writeText(copied).then(
      () => setCopy('done'),
      () => setCopy('failed'),
    );
  const text = textOf(read, t);
  const failure = t('ink.plan.copyFailed');
  const names = supplyNames(toBuy.map(({ supply }) => supply), t);

  return (
    <>
      <Message isQuiet title={`${t(`ink.plan.${toBuy.length > 1 ? 'other' : 'one'}`)} ${names}.`} text={copy === 'failed' ? `${text} ${failure}` : text}>
        {references.length > 0 && (
          <Button onClick={() => void put()}>
            <Copy size={18} aria-hidden />
            {t(copy === 'done' ? 'ink.plan.copied' : `ink.plan.copy.${references.length > 1 ? 'other' : 'one'}`)}
          </Button>
        )}
        {references.length < toBuy.length && !hasAnswered && <Button onClick={() => setAttempt((count) => count + 1)}>{t('print.retry')}</Button>}
      </Message>
      <p className="for-screen-readers" role="status">
        {copy === 'done' ? t('ink.plan.copied') : copy === 'failed' ? failure : ''}
      </p>
    </>
  );
}
