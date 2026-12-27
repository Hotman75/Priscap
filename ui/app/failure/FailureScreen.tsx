import { TriangleAlert } from 'lucide-react';
import { EmptyState } from '../../design-system/components/EmptyState';
import { resolveLanguage, translator } from '../../locales/translate';
import './failure-screen.css';

/** Shown instead of a blank window. It relies on nothing that may have failed, not even the settings. */
export function FailureScreen() {
  const t = translator(resolveLanguage('system', document.documentElement.lang || navigator.language));
  return (
    <main className="failure" role="alert">
      <EmptyState icon={TriangleAlert} title={t('failure.title')} text={t('failure.text')} />
      <button type="button" className="failure-reload" onClick={() => location.reload()}>
        {t('failure.reload')}
      </button>
    </main>
  );
}
