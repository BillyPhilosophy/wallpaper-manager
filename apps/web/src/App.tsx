import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, Route, Routes, useLocation } from 'react-router-dom';
import type { WallpaperGroup } from '@wallpaper-manager/contracts';
import { api } from './api';
import { useRemote } from './hooks';
import { SearchPage } from './pages/SearchPage';
import { LibraryPage } from './pages/LibraryPage';
import { FavoritesPage } from './pages/FavoritesPage';
import { SubscriptionsPage } from './pages/SubscriptionsPage';
import { DownloadsPage } from './pages/DownloadsPage';
import { SettingsPage } from './pages/SettingsPage';
import { DetailPage } from './pages/DetailPage';
import { AuthorPage } from './pages/AuthorPage';
import { GroupsPage } from './pages/GroupsPage';
import { DynamicBackground } from './features/appearance/DynamicBackground';
import { useAppearance } from './features/appearance/AppearanceContext';
import { CanvasEffects } from './features/canvas-effects/CanvasEffects';
import { Icon, type IconName } from './components/Icon';
import { Brand } from './components/Brand';

const navigation: { to: string; label: string; mobileLabel: string; icon: IconName; end?: boolean }[] = [
  { to: '/library', label: '我的壁纸', mobileLabel: '壁纸', icon: 'library' },
  { to: '/', label: '工坊搜索', mobileLabel: '搜索', icon: 'search', end: true },
  { to: '/groups', label: '分组管理', mobileLabel: '分组', icon: 'filter' },
  { to: '/favorites', label: '我的收藏', mobileLabel: '收藏', icon: 'heart' },
  { to: '/subscriptions', label: '订阅同步', mobileLabel: '订阅', icon: 'sync' },
  { to: '/downloads', label: '下载中心', mobileLabel: '下载', icon: 'download' },
  { to: '/settings', label: '设置', mobileLabel: '设置', icon: 'settings' },
];
const mobileTabPaths = ['/library', '/', '/favorites', '/downloads', '/settings'];

export default function App() {
  const { settings } = useAppearance();
  const [uiHidden, setUiHidden] = useState(false);
  const visibilityButton = useRef<HTMLButtonElement>(null);
  const backgroundAvailable = settings.backgroundMode !== 'off' && !!settings.backgroundId;
  const groups = useRemote<{ items: WallpaperGroup[] }>(() => api('/groups'), [], 30000);
  const location = useLocation();
  const activeGroup = new URLSearchParams(location.search).get('group');

  useEffect(() => { if (!backgroundAvailable) setUiHidden(false); }, [backgroundAvailable]);
  useEffect(() => { if (uiHidden) visibilityButton.current?.focus(); }, [uiHidden]);
  useEffect(() => {
    const keyboard = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && uiHidden) { setUiHidden(false); return; }
      const target = event.target as HTMLElement | null;
      if (event.key?.toLowerCase() !== 'h' || target?.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(target?.tagName || '')) return;
      if (backgroundAvailable) setUiHidden((value) => !value);
    };
    document.addEventListener('keydown', keyboard);
    return () => document.removeEventListener('keydown', keyboard);
  }, [backgroundAvailable, uiHidden]);
  useEffect(() => {
    const message = (event: MessageEvent) => {
      if (event.origin !== window.location.origin) return;
      if (event.data?.type !== 'wm-preview-escape' || !uiHidden) return;
      setUiHidden(false);
      visibilityButton.current?.focus();
    };
    window.addEventListener('message', message);
    return () => window.removeEventListener('message', message);
  }, [uiHidden]);

  return <>
    <DynamicBackground interactive={uiHidden}/>
    <div className={`app-shell${backgroundAvailable ? ' has-dynamic-background' : ''}${uiHidden ? ' is-ui-hidden' : ''}`} aria-hidden={uiHidden} inert={uiHidden}>
      <aside className="sidebar cut-panel cut-panel-docked">
        <Brand/>
        <nav className="primary-nav" aria-label="主导航">{navigation.map((item) => <NavLink key={item.to} to={item.to} end={item.end}><Icon name={item.icon} size={18}/><span>{item.label}</span></NavLink>)}</nav>
        <div className="sidebar-groups">
          <div className="sidebar-section-head"><span>分组</span><Link to="/groups" aria-label="管理分组">管理</Link></div>
          <Link className={location.pathname === '/library' && activeGroup === null ? 'is-selected' : ''} to="/library"><i className="sidebar-all-dot"/><span>全部壁纸</span></Link>
          {(groups.data?.items || []).map((group) => <Link key={group.id} className={location.pathname === '/library' && activeGroup === group.id ? 'is-selected' : ''} to={`/library?group=${group.id}`}><i style={{ background: group.color }}/><span>{group.name}</span><small>{group.itemCount}</small></Link>)}
        </div>
        <div className="sidebar-foot"><span className="online-dot"/>本地共享壁纸库<small>WebWallGL 3.5.0</small></div>
      </aside>
      <header className="mobile-header">
        <Brand className="mobile-brand"/>
        <NavLink className="mobile-settings" to="/settings" aria-label="设置"><Icon name="settings" size={20}/></NavLink>
      </header>
      <main>
        <CanvasEffects><Routes><Route path="/" element={<SearchPage/>}/><Route path="/library" element={<LibraryPage/>}/><Route path="/favorites" element={<FavoritesPage/>}/><Route path="/subscriptions" element={<SubscriptionsPage/>}/><Route path="/downloads" element={<DownloadsPage/>}/><Route path="/settings" element={<SettingsPage/>}/><Route path="/wallpaper/:workshopId" element={<DetailPage/>}/><Route path="/author/:steamId" element={<AuthorPage/>}/><Route path="/groups" element={<GroupsPage/>}/></Routes></CanvasEffects>
      </main>
      <nav className="mobile-tab-bar" aria-label="移动端主导航">{navigation.filter((item) => mobileTabPaths.includes(item.to)).map((item) => <NavLink key={item.to} to={item.to} end={item.end} aria-label={item.label}><Icon name={item.icon} size={20}/><span>{item.mobileLabel}</span></NavLink>)}</nav>
    </div>
    {backgroundAvailable && <button ref={visibilityButton} type="button" className={`ui-visibility-toggle${uiHidden ? ' is-hidden' : ''}`} aria-pressed={uiHidden} onClick={() => setUiHidden((value) => !value)}><Icon name={uiHidden ? 'eye' : 'eye-off'} size={18}/><span>{uiHidden ? '显示界面' : '欣赏背景'}</span></button>}
  </>;
}
