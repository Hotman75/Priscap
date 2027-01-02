import type { ReactNode } from 'react';
import { PageGroup } from '../../design-system/components/Page';
import { type Step, Steps } from '../../design-system/components/Steps';
import type { Translate } from '../../locales/translate';
import { type AdviceKind, advices } from './advice';

/** What to look at, in its order, then the test page. */
export function AdviceView({ kind, testPage, t }: { kind: AdviceKind; testPage: ReactNode; t: Translate }) {
  const steps = advices[kind].steps.map((step): Step => ('note' in step ? { title: t(step.title), note: t(step.note) } : { title: t(step.title) }));
  return (
    <>
      <PageGroup title={t('advice.look')}>
        <Steps label={t('advice.look')} steps={steps} />
      </PageGroup>
      <PageGroup title={t('advice.testPage')}>{testPage}</PageGroup>
    </>
  );
}
