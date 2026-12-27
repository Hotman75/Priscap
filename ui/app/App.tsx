import { useState } from 'react';
import type { AppInfo } from '../bridge';
import './app.css';
import { homeSection } from './navigation/sections';
import { PreferencesDialog } from './preferences/PreferencesDialog';
import { PlaceholderScreen } from './screens/PlaceholderScreen';
import { TopBar } from './shell/TopBar';

export function App({ info }: { info: AppInfo }) {
  const [section, setSection] = useState(homeSection);
  const [preferencesOpen, setPreferencesOpen] = useState(false);
  return (
    <div className="app">
      <TopBar
        iconUrl={info.iconUrl}
        current={section}
        onNavigate={setSection}
        onOpenPreferences={() => setPreferencesOpen(true)}
      />
      <main>
        <PlaceholderScreen section={section} />
      </main>
      <PreferencesDialog info={info} isOpen={preferencesOpen} onClose={() => setPreferencesOpen(false)} />
    </div>
  );
}
