import { PageGroup } from '../../design-system/components/Page';
import { usePreferences } from '../preferences/preferences';

/** What to check before buying a cartridge that the maker of the printer did not make. */
export function BeforeAnotherBrand({ appName }: { appName: string }) {
  const { t } = usePreferences();
  return (
    <PageGroup title={t('otherBrand.title')}>
      <p>
        <b>{t('otherBrand.model')}</b> {t('otherBrand.model.text')}
      </p>
      <p>
        <b>{t('otherBrand.return')}</b> {t('otherBrand.return.text')}
      </p>
      <p className="page-note">{t('otherBrand.note', { name: appName })}</p>
    </PageGroup>
  );
}
