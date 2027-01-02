import type { ReactNode } from 'react';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import { Steps } from '../../design-system/components/Steps';
import type { Translate } from '../../locales/translate';

/** Aligning is started on the printer too. */
export function AlignView({ testPage, t }: { testPage: ReactNode; t: Translate }) {
  return (
    <>
      <Message tone="info" isQuiet title={t('onPrinter.title')} text={t('onPrinter.text')} />
      <PageGroup title={t('onPrinter.screen')}>
        <Steps
          label={t('onPrinter.screen')}
          steps={[
            { title: t('align.paper') },
            { title: t('onPrinter.menu'), note: t('onPrinter.menu.note') },
            { title: t('align.choose'), note: t('align.choose.note') },
          ]}
        />
        <p className="page-note">{t('align.cost')}</p>
      </PageGroup>
      <PageGroup title={t('cleaned.check')}>{testPage}</PageGroup>
    </>
  );
}
