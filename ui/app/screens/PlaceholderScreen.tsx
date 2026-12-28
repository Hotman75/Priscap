import { ChevronLeft, type LucideIcon } from 'lucide-react';
import { Button } from '../../design-system/components/Button';
import { EmptyState } from '../../design-system/components/EmptyState';
import type { TextKey } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';

/** Shown for the screens that are not built yet. */
export function PlaceholderScreen({ label, icon, onBack }: { label: TextKey; icon: LucideIcon; onBack?(): void }) {
  const { t } = usePreferences();
  return (
    <EmptyState icon={icon} title={t('placeholder.title', { screen: t(label) })} text={t('placeholder.text')}>
      {onBack && (
        <Button onClick={onBack}>
          <ChevronLeft size={18} aria-hidden />
          {t('common.back')}
        </Button>
      )}
    </EmptyState>
  );
}
