import type { SaveFormat } from '../../bridge/contract.generated';
import type { Translate } from '../../locales/translate';

/** Short enough for a button: the list of formats says the rest. */
export function formatName(format: SaveFormat, t: Translate): string {
  if (format === 'archivePdf') return t('save.start.archivePdf');
  return t(`save.format.${format === 'searchablePdf' ? 'pdf' : format}`);
}
