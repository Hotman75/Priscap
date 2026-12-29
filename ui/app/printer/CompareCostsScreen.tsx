import type { CostComparison, CostOffers, PrinterCard } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { Message } from '../../design-system/components/Message';
import { Page } from '../../design-system/components/Page';
import type { TextKey } from '../../locales/translate';
import { isCountedInCents, parseCents, parsePages } from '../preferences/amounts';
import { parseAmount } from '../preferences/money';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { usePrinters } from '../printers/printers';
import './compare-costs-screen.css';
import { describePlan, describeSpending, describeTank } from './costWording';
import { OfferCard } from './OfferCard';
import { OfferField } from './OfferField';
import { useCosts } from './useCosts';

const waiting: Readonly<Record<Exclude<CostComparison['state'], 'ready'>, { title: TextKey; text: TextKey; asksForPrices: boolean }>> = {
  early: { title: 'costs.early', text: 'costs.early.text', asksForPrices: true },
  unpriced: { title: 'costs.unpriced', text: 'costs.unpriced.text', asksForPrices: true },
  levelsTooHigh: { title: 'costs.levels', text: 'costs.levels.text', asksForPrices: false },
  unmeasured: { title: 'costs.unmeasured', text: 'costs.unmeasured.text', asksForPrices: false },
};

/** What the cartridges cost each month, next to the offers that the user has in mind. */
export function CompareCostsScreen({ printer, onBack }: { printer: PrinterCard; onBack(): void }) {
  const { t } = usePreferences();
  const formats = useFormats();
  const { bridge } = usePrinters();
  const { data: costs, failure, retry, write } = useCosts('printers.costComparison', printer);
  const back = { text: t('printer.maintenance'), onPress: onBack };

  if (!costs) {
    return (
      <Page title={t('costs.title')} back={back}>
        {failure && (
          <Message title={t('costs.failed')}>
            <Button onClick={retry}>{t('print.retry')}</Button>
          </Message>
        )}
      </Page>
    );
  }

  const { currency, spending, offers, plan, tank, since } = costs;
  if (costs.state !== 'ready' || !spending) {
    const { title, text, asksForPrices } = waiting[costs.state === 'ready' ? 'unmeasured' : costs.state];
    const start = costs.state === 'early' && since ? ` ${t('costs.started', { day: formats.dayOfYear(new Date(since)) })}` : '';
    return (
      <Page title={t('costs.title')} back={back}>
        <Message tone="info" title={t(title)} text={t(text) + start}>
          {asksForPrices && <Button onClick={onBack}>{t('costs.enterPrices')}</Button>}
        </Message>
      </Page>
    );
  }

  const keep = (change: Partial<CostOffers>) =>
    write((current) => bridge.call('printers.setCostOffers', { id: printer.id, offers: { ...current.offers, ...change } }));
  const { count, offerPrice, roundedPrice, unitCost } = formats;
  const priceField = {
    read: (text: string) => parseAmount(text, currency),
    invalid: t('ink.cost.invalid', { example: offerPrice(20, currency) }),
  };
  const inCents = isCountedInCents(currency);
  const pageCost = offers.tankPageCost;
  // Dividing then multiplying by a hundred leaves crumbs, such as 0.7000000000000001.
  const writtenPageCost = pageCost === null ? '' : inCents ? count(Math.round(pageCost * 100_000) / 1000) : unitCost(pageCost, currency);

  return (
    <Page title={t('costs.title')} back={back}>
      <section className="cost-card">
        <p>{t('costs.now')}</p>
        <p className="cost-now">
          <b>{roundedPrice(spending.perMonth, currency)}</b> {t('costs.now.month')}
        </p>
        <p className="page-note">{describeSpending(spending, currency, t, formats)}</p>
      </section>
      <OfferCard title={t('costs.plan')} verdict={plan && describePlan(plan, spending, currency, t, formats)}>
        <OfferField
          {...priceField}
          label={t('costs.plan.price')}
          written={offers.planPrice === null ? '' : offerPrice(offers.planPrice, currency)}
          onSave={(planPrice) => keep({ planPrice })}
        />
        <OfferField
          label={t('costs.plan.pages')}
          written={offers.planPages === null ? '' : count(offers.planPages)}
          read={parsePages}
          invalid={t('costs.plan.pages.invalid', { example: '50' })}
          isWhole
          onSave={(planPages) => keep({ planPages })}
        />
      </OfferCard>
      <OfferCard title={t('costs.tank')} verdict={tank && describeTank(tank, t)}>
        <OfferField
          {...priceField}
          label={t('costs.tank.price')}
          written={offers.tankPrice === null ? '' : offerPrice(offers.tankPrice, currency)}
          onSave={(tankPrice) => keep({ tankPrice })}
        />
        <OfferField
          label={t(inCents ? 'costs.tank.pageInCents' : 'costs.tank.page')}
          written={writtenPageCost}
          read={(text) => (inCents ? parseCents(text, currency) : parseAmount(text, currency, true))}
          invalid={inCents ? t('costs.tank.cents.invalid', { example: count(0.5) }) : t('ink.cost.invalid', { example: unitCost(0.05, currency) })}
          onSave={(tankPageCost) => keep({ tankPageCost })}
        />
      </OfferCard>
      <p className="page-note">{t('costs.independent')}</p>
    </Page>
  );
}
