import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { type ContentRating, type Page, type Wallpaper, type WallpaperGroup, type WallpaperType } from '@wallpaper-manager/contracts';
import { api } from '../api';
import { useRemote } from '../hooks';
import { MultiSelectFilter } from '../components/MultiSelectFilter';
import { WallpaperCard } from '../components/WallpaperCard';
import { Icon } from '../components/Icon';
import { Pagination } from '../components/Pagination';
import { DensityControl, useGridDensity } from '../components/GridDensity';
import { GroupMenu } from '../features/groups/GroupMenu';
import { defaultLibraryGroup } from '../features/groups/preferences';
import { librarySession, ratingOptions, saveLibrarySession, typeOptions } from '../features/library/session';
import { rememberDetailSequence } from '../features/detail/navigation';
import { SkeletonGrid } from '../components/SkeletonGrid';

export function LibraryPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const urlGroup = searchParams.get('group');
  const [q, setQ] = useState(librarySession.q);
  const [types, setTypes] = useState<WallpaperType[]>(librarySession.types);
  const [ratings, setRatings] = useState<ContentRating[]>(librarySession.ratings);
  const [localGroup, setLocalGroup] = useState(defaultLibraryGroup);
  const groupId = urlGroup !== null ? urlGroup : localGroup;
  const previousUrlGroup = useRef(urlGroup);
  const [page, setPage] = useState(librarySession.page);
  const [selectionMode, setSelectionMode] = useState(false);
  const [selected, setSelected] = useState<string[]>([]);
  const [targetGroup, setTargetGroup] = useState('');
  const [bulkBusy, setBulkBusy] = useState(false);
  const [density, setDensity] = useGridDensity();
  const groups = useRemote<{ items: WallpaperGroup[]; system?: { all: number; ungrouped: number } }>((signal) => api('/groups', { signal }), [], 0, '/groups');
  const listParams = new URLSearchParams({ q, status: 'downloaded', page: String(page), pageSize: '24' });
  if (types.length < typeOptions.length) listParams.set('type', types.join(','));
  if (ratings.length < ratingOptions.length) listParams.set('rating', ratings.join(','));
  if (groupId) listParams.set('groupId', groupId);
  const listUrl = `/wallpapers?${listParams}`;
  const { data, error, loading, reload } = useRemote<Page<Wallpaper>>((signal) => {
    if (!types.length || !ratings.length) return Promise.resolve({ items: [], page, pageSize: 24, total: 0 });
    return api(listUrl, { signal });
  }, [q, types, ratings, groupId, page], 0, listUrl);
  const maxPage = Math.max(1, Math.ceil((data?.total || 0) / 24));
  const resetPage = () => { librarySession.page = 1; setPage(1); };
  useEffect(() => {
    if (previousUrlGroup.current !== urlGroup) {
      previousUrlGroup.current = urlGroup;
      setLocalGroup(urlGroup ?? '');
      resetPage();
    }
  }, [urlGroup]);
  useEffect(() => { if (data && page > maxPage) goToPage(maxPage); }, [data, page, maxPage]);
  useEffect(() => {
    if (data?.items.length) rememberDetailSequence(data.items.map((item) => item.workshopId), '/library', '返回我的壁纸');
  }, [data]);
  const changeQ = (value: string) => { librarySession.q = value; resetPage(); saveLibrarySession(); setQ(value); };
  const changeTypes = (values: WallpaperType[]) => { librarySession.types = values; resetPage(); saveLibrarySession(); setTypes(values); };
  const changeRatings = (values: ContentRating[]) => { librarySession.ratings = values; resetPage(); saveLibrarySession(); setRatings(values); };
  const changeGroup = (value: string) => {
    resetPage();
    setLocalGroup(value);
    const next = new URLSearchParams(searchParams);
    if (value) next.set('group', value); else next.delete('group');
    setSearchParams(next, { replace: true });
  };
  const goToPage = (next: number) => {
    if (next === page) return;
    librarySession.page = next; saveLibrarySession(); setPage(next);
  };
  const refresh = () => { reload(); groups.reload(); };
  const remove = async (id: string) => { if (!confirm('确定从网站与共享壁纸目录删除这张壁纸？')) return; await api(`/wallpapers/${id}`, { method: 'DELETE' }); refresh(); };
  const toggleSelected = (id: string) => setSelected((current) => current.includes(id) ? current.filter((value) => value !== id) : [...current, id]);
  const toggleSelectionMode = () => { setSelectionMode((value) => !value); setSelected([]); setTargetGroup(''); };
  const applyGroups = async (mode: 'join' | 'remove' | 'removeAll') => {
    if (!selected.length || !targetGroup) return;
    if (mode === 'removeAll' && !window.confirm('确定将所选壁纸移出全部分组？不会删除壁纸文件。')) return;
    setBulkBusy(true);
    try {
      const results = await Promise.allSettled(selected.map((id) => {
        const current = data?.items.find((item) => item.workshopId === id)?.groupIds || [];
        const groupIds = mode === 'removeAll' ? [] : mode === 'join' ? [...new Set([...current, targetGroup])] : current.filter((id) => id !== targetGroup);
        return api(`/wallpapers/${id}/groups`, { method: 'PUT', body: JSON.stringify({ groupIds }) });
      }));
      const failed = results.filter((result) => result.status === 'rejected').length;
      refresh();
      setSelected([]); setSelectionMode(false); setTargetGroup('');
      if (failed) window.alert(`${failed} 张壁纸设置失败，其余已成功。`);
    } finally { setBulkBusy(false); }
  };
  const targetJoinedCount = targetGroup && targetGroup !== 'none'
    ? selected.filter((id) => data?.items.find((item) => item.workshopId === id)?.groupIds?.includes(targetGroup)).length
    : 0;
  const groupItems = groups.data?.items || [];
  return <section aria-busy={loading}>
    <div className="page-heading"><div><h1>我的壁纸</h1><p>按分组整理已下载壁纸，分组关联不会改变本地文件位置。</p></div><Link className="button-link" to="/groups">管理分组</Link></div>
    <div className="toolbar-panel cut-panel">
      <div className="filters library-filters"><input placeholder="筛选标题或 ID" aria-label="筛选标题或 ID" value={q} onChange={(event) => changeQ(event.target.value)}/><MultiSelectFilter label="类型" options={typeOptions} selected={types} onChange={changeTypes}/><MultiSelectFilter label="内容分级" options={ratingOptions} selected={ratings} onChange={changeRatings}/><GroupMenu groups={groupItems} selected={groupId} onSelect={changeGroup} reload={groups.reload}/><button type="button" className={`secondary${selectionMode ? ' is-active' : ''}`} onClick={toggleSelectionMode}>{selectionMode ? '取消批量' : '批量分组'}</button></div>
      <div className="grid-toolbar"><div className="grid-summary">{data ? `共 ${data.total} 张` : '壁纸库'}{groupId && groupId !== 'none' ? ` · ${groupItems.find((group) => group.id === groupId)?.name || ''}` : ''}</div><DensityControl value={density} onChange={setDensity}/></div>
    </div>
    <div className="group-chips" aria-label="按分组筛选"><button type="button" className={!groupId ? 'group-chip is-selected' : 'group-chip'} aria-pressed={!groupId} onClick={() => changeGroup('')}>全部{groups.data?.system ? ` ${groups.data.system.all}` : ''}</button><button type="button" className={groupId === 'none' ? 'group-chip is-selected' : 'group-chip'} aria-pressed={groupId === 'none'} onClick={() => changeGroup('none')}>未分组{groups.data?.system ? ` ${groups.data.system.ungrouped}` : ''}</button>{groupItems.map((group) => <button type="button" key={group.id} className={groupId === group.id ? 'group-chip is-selected' : 'group-chip'} aria-pressed={groupId === group.id} onClick={() => changeGroup(group.id)}><i style={{ background: group.color }}/><span>{group.name}</span><small>{group.itemCount}</small></button>)}</div>
    {error && <div className="error-state">{error}<button className="text-button" onClick={reload}>重试</button></div>}
    {loading && data && <div className="inline-loading" role="status">正在更新壁纸库…</div>}
    {loading && !data ? <SkeletonGrid label="正在读取壁纸库…"/> : <div className={`wallpaper-grid${density === 'compact' ? ' is-compact' : ''}${loading ? ' is-loading' : ''}`}>{data?.items.map((wallpaper) => {
      const item = { ...wallpaper, metadataJson: wallpaper.metadataJson as Record<string, unknown>, localStatus: wallpaper.status, previewContentType: null };
      return <WallpaperCard key={wallpaper.workshopId} item={item} mode="library" fileSizeBytes={wallpaper.fileSizeBytes} onFavoriteChange={refresh} onDelete={(id) => void remove(id)} selectionMode={selectionMode} selected={selected.includes(wallpaper.workshopId)} onToggleSelect={toggleSelected}/>;
    })}</div>}
    {!loading && !error && data && !data.items.length ? <div className="empty-state">还没有匹配的壁纸。</div> : null}
    <Pagination page={page} pageSize={data?.pageSize || 24} total={data?.total || 0} loading={loading} onPageChange={goToPage}/>
    {selectionMode && <div className="bulk-group-bar" role="region" aria-label="批量分组操作">
      <div className="bulk-group-head"><strong>已选 {selected.length} 张</strong><button type="button" className="text-button" onClick={() => setSelected(data?.items.map((item) => item.workshopId) || [])}>选择本页</button></div>
      <select aria-label="目标分组" value={targetGroup} onChange={(event) => setTargetGroup(event.target.value)}><option value="">选择目标分组</option><option value="none">移出所有分组</option>{groupItems.map((group) => <option key={group.id} value={group.id}>{group.name}</option>)}</select>
      {targetGroup && targetGroup !== 'none' && <span className="muted bulk-summary">{targetJoinedCount} 张已加入 · {selected.length - targetJoinedCount} 张将变更</span>}
      <div className="bulk-group-actions"><button type="button" className="btn-cut" disabled={bulkBusy || !selected.length || targetGroup === 'none'} onClick={() => void applyGroups('join')}>加入分组</button><button type="button" className="secondary" disabled={bulkBusy || !selected.length || targetGroup === 'none'} onClick={() => void applyGroups('remove')}>从分组移除</button><button type="button" className="secondary danger-text" disabled={bulkBusy || !selected.length || targetGroup !== 'none'} onClick={() => void applyGroups('removeAll')}>移出全部分组</button></div>
      <button type="button" className="bulk-close" aria-label="退出批量模式" title="退出批量模式" onClick={toggleSelectionMode}><Icon name="close" size={18}/></button>
    </div>}
  </section>;
}
