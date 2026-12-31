import { Bot, Cpu, Drama, Fish, MessagesSquare, PanelLeft, ScrollText } from 'lucide-react';
import { useState } from 'react';

import { request } from './api/client';
import type { Status } from './api/types';
import { BrandLogo } from './components/BrandLogo';
import { IdentityBadge } from './components/IdentityBadge';
import { useHashRoute, useLoad } from './hooks';
import { ActivityPage } from './pages/ActivityPage';
import { AquariumPage } from './pages/AquariumPage';
import { BotPage } from './pages/BotPage';
import { BotsPage } from './pages/BotsPage';
import { DiscussionsPage } from './pages/DiscussionsPage';
import { ModelPage } from './pages/ModelPage';
import { PersonasPage } from './pages/PersonasPage';

const PAGES = [
  { path: 'bots', label: 'Bots', icon: Bot },
  { path: 'chats', label: 'Discussions', icon: MessagesSquare },
  { path: 'personas', label: 'Personas', icon: Drama },
  { path: 'aquarium', label: 'Aquarium', icon: Fish },
  { path: 'model', label: 'Modèle', icon: Cpu },
  { path: 'activity', label: 'Activité', icon: ScrollText },
];

/** Under this width (a tablet held upright) the menu starts folded and gets out of the way once a page is chosen. */
const NARROW = '(max-width: 1000px)';
const MENU_KEY = 'miarr.menuFolded';

function isNarrow() {
  return window.matchMedia?.(NARROW).matches ?? false;
}

export function App() {
  const route = useHashRoute();
  const page = route[0] ?? 'bots';
  const status = useLoad(() => request<Status>('GET', '/api/status'), 'status');
  const [folded, setFolded] = useState(() => isNarrow() || window.localStorage.getItem(MENU_KEY) === 'true');

  function toggle() {
    if (!isNarrow()) window.localStorage.setItem(MENU_KEY, String(!folded));
    setFolded(!folded);
  }

  return (
    <div className="app">
      <header className="header">
        <button
          type="button"
          className="menu-toggle"
          aria-controls="main-menu"
          aria-expanded={!folded}
          aria-label={folded ? 'Afficher le menu' : 'Masquer le menu'}
          onClick={toggle}
        >
          <PanelLeft size={20} aria-hidden />
        </button>
        <a className="brand" href="#/bots">
          <BrandLogo size={44} />
          <span>Miarr</span>
        </a>
        {status.data?.telegramMode === 'Fake' && <span className="badge warning">Mode simulé</span>}
      </header>
      <div className="main">
        <aside id="main-menu" className={folded ? 'sidebar folded' : 'sidebar'}>
          <nav aria-label="Menu principal" className="menu">
            {PAGES.map(({ path, label, icon: Icon }) => (
              <a
                key={path}
                href={`#/${path}`}
                className={page === path ? 'nav-item active' : 'nav-item'}
                // On a small screen the menu is opened to go somewhere: once chosen, it gets out of the way.
                onClick={() => isNarrow() && setFolded(true)}
              >
                <Icon size={18} aria-hidden />
                {label}
              </a>
            ))}
          </nav>
          {status.data && <IdentityBadge status={status.data} />}
        </aside>
        <main className="content">
          {page === 'bots' && !route[1] && <BotsPage />}
          {page === 'bots' && route[1] && (
            <BotPage key={route[1]} id={Number(route[1])} tab={route[2] ?? 'connexion'} />
          )}
          {page === 'chats' && <DiscussionsPage initialChatId={Number(route[1]) || undefined} />}
          {page === 'personas' && <PersonasPage />}
          {page === 'aquarium' && <AquariumPage />}
          {page === 'model' && <ModelPage />}
          {page === 'activity' && <ActivityPage />}
        </main>
      </div>
    </div>
  );
}
