import type { InkWatch } from '../../bridge';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';
import { counted } from '../print/wording';
import { ShareBars } from './ShareBars';

/** What makes this printer clean itself, once its counters were followed for long enough. */
export function InkCauses({ watch }: { watch: InkWatch }) {
  const { t } = usePreferences();
  const { days, daysLeft, pages, causes } = watch;
  return (
    <PageGroup title={t('ink.causes')}>
      {daysLeft > 0 ? (
        <Message tone="info" title={t('ink.watching')} text={`${t('ink.watching.how')} ${counted('ink.watching.left', daysLeft, t)}`} />
      ) : (
        <>
          {causes.length > 0 ? (
            <ShareBars shares={causes.map(({ cause, percent }) => ({ name: t(`ink.cause.${cause}`), percent }))} />
          ) : (
            <p>{t('ink.causes.none')}</p>
          )}
          <p className="page-note">{t('ink.causes.source', { days: `${days}`, pages: `${pages}` })}</p>
        </>
      )}
    </PageGroup>
  );
}
