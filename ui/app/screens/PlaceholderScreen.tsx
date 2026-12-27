import { EmptyState } from '../../design-system/components/EmptyState';
import { type Section, sections } from '../navigation/sections';
import { usePreferences } from '../preferences/preferences';

/** Shown for the sections that are not built yet. */
export function PlaceholderScreen({ section }: { section: Section }) {
  const { t } = usePreferences();
  const { icon, label } = sections.find((item) => item.id === section)!;
  return (
    <EmptyState icon={icon} title={t('placeholder.title', { screen: t(label) })} text={t('placeholder.text')} />
  );
}
