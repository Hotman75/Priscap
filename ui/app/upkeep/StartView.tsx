import type { ReactNode } from 'react';
import { Button } from '../../design-system/components/Button';
import { List, Row } from '../../design-system/components/List';
import { Message } from '../../design-system/components/Message';
import { PageGroup } from '../../design-system/components/Page';
import type { Translate } from '../../locales/translate';
import type { AdviceKind } from './advice';

interface Props {
  hasInk: boolean | null;
  isCleaning: boolean;
  testPage: ReactNode;
  onClean(): void;
  onSteps(): void;
  onAlign(): void;
  onAdvice(kind: AdviceKind): void;
  t: Translate;
}

/** The test page, or what the user already sees. */
export function StartView({ hasInk, isCleaning, testPage, onClean, onSteps, onAlign, onAdvice, t }: Props) {
  return (
    <>
      {isCleaning && (
        <Message tone="info" isQuiet title={t('cleaning.underWay')} text={t('cleaning.underWay.text')}>
          <Button onClick={onSteps}>{t('cleaning.underWay.open')}</Button>
        </Message>
      )}
      <PageGroup title={t('wrongPages.start')}>
        <p>{t('wrongPages.start.text')}</p>
        {testPage}
      </PageGroup>
      <PageGroup title={t('wrongPages.seen')}>
        {hasInk === false ? (
          <List label={t('wrongPages.seen')}>
            <Row title={t('light.title')} note={t('tonerLight.link')} onPress={() => onAdvice('tonerLight')} />
            <Row title={t('marks.title')} note={t('marks.link')} onPress={() => onAdvice('marks')} />
            <Row title={t('powder.title')} note={t('powder.link')} onPress={() => onAdvice('powder')} />
            <Row title={t('blank.title')} note={t('tonerBlank.link')} onPress={() => onAdvice('tonerBlank')} />
          </List>
        ) : (
          <List label={t('wrongPages.seen')}>
            <Row title={t('wrongPages.bands')} note={t('wrongPages.bands.link')} onPress={onClean} />
            <Row title={t('wrongPages.blurry')} note={t('wrongPages.blurry.link')} onPress={onAlign} />
            <Row title={t('light.title')} onPress={() => onAdvice('light')} />
            <Row title={t('smears.title')} onPress={() => onAdvice('smears')} />
            <Row title={t('blank.title')} onPress={() => onAdvice('blank')} />
          </List>
        )}
        {hasInk === false && <p className="page-note">{t('wrongPages.laser')}</p>}
      </PageGroup>
    </>
  );
}
