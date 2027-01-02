import type { RefillableCartridge, RefillEstimate } from '../../bridge';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';
import { counted } from '../print/wording';

interface Props {
  app: { name: string };
  title: string;
  cartridge: RefillableCartridge;
  canCount: boolean;
  /** The only one: its button is what the screen is for. */
  isAlone: boolean;
  isBusy: boolean;
  onNote(isRefilled: boolean): void;
}

export function RefilledCartridge({ app, title, cartridge: { fullPages, estimate }, canCount, isAlone, isBusy, onNote }: Props) {
  const { t } = usePreferences();
  const { count, dayOfYear } = useFormats();

  const leftOf = ({ pagesSince, pagesLeft }: RefillEstimate) => {
    if (pagesSince === null) return t('refills.lost');
    if (pagesLeft === null) return t('refills.counting');
    return pagesLeft === 0 ? t('refills.over') : counted('refills.left', pagesLeft, t, count(pagesLeft));
  };
  const noteOf = ({ at, pagesSince }: RefillEstimate) => {
    const day = t('refills.day', { day: dayOfYear(new Date(at)) });
    return pagesSince === null || pagesSince === 0 ? day : `${day}, ${counted('refills.since', pagesSince, t, count(pagesSince))}`;
  };

  return (
    <PageGroup title={title}>
      {estimate ? (
        <List label={title}>
          <Row title={leftOf(estimate)} note={noteOf(estimate)}>
            {estimate.pagesLeft !== null && <span className="row-value">{t('refills.estimate')}</span>}
          </Row>
        </List>
      ) : (
        canCount && <p>{fullPages === null ? t('refills.noYield', { name: app.name }) : t('refills.yield', { name: app.name, pages: counted('refills.pages', fullPages, t, count(fullPages)) })}</p>
      )}
      <div className="refill-actions">
        {canCount && (
          <Button kind={isAlone && !estimate ? 'main' : 'plain'} disabled={isBusy} aria-description={title} onClick={() => onNote(true)}>
            {t(estimate ? 'refills.again' : 'refills.now')}
          </Button>
        )}
        {estimate && (
          <Button kind="quiet" disabled={isBusy} aria-description={title} onClick={() => onNote(false)}>
            {t('refills.stop')}
          </Button>
        )}
      </div>
    </PageGroup>
  );
}
