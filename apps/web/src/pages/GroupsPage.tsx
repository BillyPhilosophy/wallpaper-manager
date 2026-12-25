import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { WallpaperGroup } from '@wallpaper-manager/contracts';
import { api, post } from '../api';
import { useRemote } from '../hooks';
import { defaultLibraryGroup, setDefaultLibraryGroup } from '../features/groups/preferences';
import { Icon } from '../components/Icon';

const palette = ['#E8A33D', '#52B788', '#5B9BD5', '#8E7CC3', '#E5645C', '#D979B8', '#4FB3BF'];

export function GroupsPage() {
  const { data, error, loading, reload } = useRemote<{ items: WallpaperGroup[]; system: { all: number; ungrouped: number } }>(() => api('/groups'), []);
  const [name, setName] = useState('');
  const [color, setColor] = useState(palette[0]);
  const [defaultGroup, setDefaultGroup] = useState(defaultLibraryGroup);
  const [busy, setBusy] = useState(false);
  const groups = data?.items || [];
  const run = async (action: () => Promise<unknown>) => {
    setBusy(true);
    try { await action(); reload(); }
    catch (error) { alert(error instanceof Error ? error.message : '分组操作失败'); }
    finally { setBusy(false); }
  };
  const create = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    await run(() => post('/groups', { name: name.trim(), color }));
    setName('');
  };
  const rename = (group: WallpaperGroup) => {
    const next = window.prompt('新的分组名称', group.name)?.trim();
    if (next && next !== group.name) void run(() => api(`/groups/${group.id}`, { method: 'PATCH', body: JSON.stringify({ name: next }) }));
  };
  const changeColor = (group: WallpaperGroup, nextColor: string) => {
    if (nextColor.toLowerCase() === group.color.toLowerCase()) return;
    void run(() => api(`/groups/${group.id}`, { method: 'PATCH', body: JSON.stringify({ color: nextColor }) }));
  };
  const remove = (group: WallpaperGroup) => {
    if (!window.confirm(`删除分组“${group.name}”？不会删除壁纸文件。`)) return;
    void run(async () => {
      await api(`/groups/${group.id}`, { method: 'DELETE' });
      if (defaultGroup === group.id) { setDefaultGroup(''); setDefaultLibraryGroup(''); }
    });
  };
  const changeDefault = (value: string) => { setDefaultGroup(value); setDefaultLibraryGroup(value); };
  return <section aria-busy={loading}>
    <Link className="back-link" to="/library">← 返回我的壁纸</Link>
    <div className="page-heading"><div><h1>分组管理</h1><p>分组只整理壁纸的数据库关联，不移动源文件。</p></div></div>
    <div className="groups-manager-grid">
      <article className="settings-card group-create-card cut-panel">
        <h2>创建分组</h2>
        <form className="group-manager-create" onSubmit={(event) => void create(event)}>
          <label>名称<input value={name} maxLength={40} onChange={(event) => setName(event.target.value)} placeholder="例如：夜景、动漫、常用" required/></label>
          <div className="group-color-field"><span className="setting-label">分组颜色</span><div className="color-palette" role="group" aria-label="色板选择器">{palette.map((swatch) => <button type="button" key={swatch} className={`color-swatch${color.toLowerCase() === swatch.toLowerCase() ? ' is-selected' : ''}`} style={{ background: swatch }} aria-label={`选择颜色 ${swatch}`} aria-pressed={color.toLowerCase() === swatch.toLowerCase()} onClick={() => setColor(swatch)}>{color.toLowerCase() === swatch.toLowerCase() && <Icon name="check" size={14}/>}</button>)}<label className="custom-color-swatch" title="自定义颜色"><span aria-hidden="true">+</span><input type="color" aria-label="自定义分组颜色" value={color} onChange={(event) => setColor(event.target.value)}/></label></div></div>
          <button type="submit" className="btn-cut" disabled={busy || !name.trim()}>创建分组</button>
        </form>
        <label className="default-group-setting">壁纸库默认展示<select value={defaultGroup} onChange={(event) => changeDefault(event.target.value)}><option value="">全部分组</option><option value="none">未分组</option>{groups.map((group) => <option key={group.id} value={group.id}>{group.name}</option>)}</select></label>
        <p>默认展示设置保存在当前浏览器，各设备可以分别选择。</p>
      </article>
      <article className="settings-card group-list-card cut-panel">
        <div className="card-title-row"><h2>全部分组</h2><span className="count-badge">{groups.length}</span></div>
        {error && <p className="error-text">{error}</p>}
        {loading && !data ? <p className="muted">正在读取分组…</p> : <div className="group-manager-list">
          <div className="group-manager-item system-group-item"><span className="group-system-icon"><Icon name="library" size={17}/></span><div className="group-row-copy"><Link to="/library"><strong>全部壁纸</strong></Link><span>{data?.system?.all ?? 0} 张壁纸 · 系统视图</span></div></div>
          <div className="group-manager-item system-group-item"><span className="group-system-icon"><Icon name="filter" size={17}/></span><div className="group-row-copy"><Link to="/library?group=none"><strong>未分组</strong></Link><span>{data?.system?.ungrouped ?? 0} 张壁纸 · 系统视图</span></div></div>
          {groups.map((group) => <div className="group-manager-item" key={group.id}>
            <label className="group-color-dot" title="修改颜色" style={{ background: group.color }}><input type="color" aria-label={`修改 ${group.name} 的颜色`} value={group.color} disabled={busy} onChange={(event) => changeColor(group, event.target.value)}/></label>
            <div className="group-row-copy"><Link to={`/library?group=${group.id}`}><strong>{group.name}</strong></Link><span>{group.itemCount} 张壁纸</span></div>
            <div className="group-row-actions"><button type="button" className="secondary" disabled={busy} onClick={() => rename(group)}>重命名</button><button type="button" className="text-button danger-text" disabled={busy} onClick={() => remove(group)}>删除</button></div>
          </div>)}
          {!loading && !groups.length && <p className="muted">还没有分组，先创建一个。</p>}
        </div>}
      </article>
    </div>
  </section>;
}
