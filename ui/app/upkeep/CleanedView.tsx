import type { ReactNode } from 'react';
import type { CleaningLevel } from '../../bridge';
import { List, Row } from '../../design-system/components/List';
import { PageGroup } from '../../design-system/components/Page';
import type { Translate } from '../../locales/translate';
import { counted } from '../print/wording';
import { supplyName } from '../printers/wording';

/** What the cleaning used, as far as the printer says, then the page that shows whether it helped. */
export function CleanedView({ levels, testPage, t }: { levels: readonly CleaningLevel[]; testPage: ReactNode; t: Translate }) {
  return (
    <>
      <PageGroup title={t('cleaned.used')}>
        {levels.length > 0 ? (
          <>
            <List label={t('cleaned.used')}>
              {levels.map(({ name, colors, before, after }, index) => (
                <Row key={index} title={supplyName({ name, colors, kind: 'ink' }, t)} note={t('cleaned.levels', { before: `${before}`, after: `${after}` })}>
                  <span className="row-value">{before > after ? counted('cleaned.points', before - after, t) : t('cleaned.same')}</span>
                </Row>
              ))}
            </List>
            <p className="page-note">{t('cleaned.note')}</p>
          </>
        ) : (
          <p>{t('cleaned.unknown')}</p>
        )}
      </PageGroup>
      <PageGroup title={t('cleaned.check')}>{testPage}</PageGroup>
    </>
  );
}
