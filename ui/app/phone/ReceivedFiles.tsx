import { FileText, Lock, Trash2 } from 'lucide-react';
import type { ReceivedFile } from '../../bridge';
import '../../design-system/components/icon-button.css';
import { List } from '../../design-system/components/List';
import type { Translate } from '../../locales/translate';
import { usePreferences } from '../preferences/preferences';
import { useFormats } from '../preferences/useFormats';

/** What the phone has sent, before anything is printed. */
export function ReceivedFiles({ files, label, onRemove }: { files: readonly ReceivedFile[]; label: string; onRemove(id: string): void }) {
  const { t } = usePreferences();
  const { size } = useFormats();
  return (
    <List label={label}>
      {files.map((file) => (
        <li key={file.id} className="row">
          <span className="phone-picture">
            {file.picture ? <img src={file.picture} alt="" /> : file.pages === 0 ? <Lock size={20} strokeWidth={1.75} aria-hidden /> : <FileText size={20} strokeWidth={1.75} aria-hidden />}
          </span>
          <span className="row-text">
            {file.name}
            <small>{describe(file, size(file.size), t)}</small>
          </span>
          <button type="button" className="icon-button" aria-label={t('phone.delete', { name: file.name })} onClick={() => onRemove(file.id)}>
            <Trash2 size={18} aria-hidden />
          </button>
        </li>
      ))}
    </List>
  );
}

function describe({ picture, pages }: ReceivedFile, size: string, t: Translate): string {
  if (picture) return t('phone.photo', { size });
  if (pages === 0) return t('phone.locked', { size });
  return t(`phone.pages.${pages === 1 ? 'one' : 'other'}`, { count: String(pages), size });
}
