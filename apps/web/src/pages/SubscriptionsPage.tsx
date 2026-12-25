import { useEffect, useState } from 'react';
import type { ContentRating, Page, SteamAuthState, Wallpaper, WallpaperType } from '@wallpaper-manager/contracts';
import { api, post } from '../api';
import { useRemote } from '../hooks';
import { MultiSelectFilter } from '../components/MultiSelectFilter';
import { WallpaperCard } from '../components/WallpaperCard';
import { Pagination } from '../components/Pagination';
import { DensityControl, useGridDensity } from '../components/GridDensity';
import { ratingOptions, typeOptions } from '../features/library/session';
import { rememberDetailSequence } from '../features/detail/navigation';
import { SkeletonGrid } from '../components/SkeletonGrid';

type SyncState = { status: 'idle' | 'running' | 'succeeded' | 'failed'; total: number; synced: number; message: string | null; updatedAt: string };

export function SubscriptionsPage() {
  const auth = useRemote<SteamAuthState>(() => api('/steam/auth/status'), []);
  const sync = useRemote<SyncState>(() => api('/workshop/subscriptions/sync'), [], 2000);
  const [steamId, setSteamId] = useState('');
  const [syncBusy, setSyncBusy] = useState(false);
  const [message, setMessage] = useState('');
  const [q, setQ] = useState('');
  const [types, setTypes] = useState<WallpaperType[]>(typeOptions.map((option) => option.value));
  const [ratings, setRatings] = useState<ContentRating[]>(ratingOptions.map((option) => option.value));
  const [page, setPage] = useState(1);
  const [busyId, setBusyId] = useState('');
  const [density, setDensity] = useGridDensity();
  const list = useRemote<Page<Wallpaper>>(() => {
    if (!types.length || !ratings.length) return Promise.resolve({ items: [], page, pageSize: 24, total: 0 });
    const params = new URLSearchParams({ subscribed: 'true', q, page: String(page), pageSize: '24' });
    if (types.length < typeOptions.length) params.set('type', types.join(','));
    if (ratings.length < ratingOptions.length) params.set('rating', ratings.join(','));
    return api(`/wallpapers?${params}`);
  }, [q, types, ratings, page]);
  useEffect(() => { if (auth.data?.steamId) setSteamId(auth.data.steamId); }, [auth.data?.steamId]);
  useEffect(() => { if (sync.data?.status === 'succeeded') list.reload(); }, [sync.data?.status]);
  useEffect(() => { if (list.data?.items.length) rememberDetailSequence(list.data.items.map((item) => item.workshopId), '/subscriptions', '返回订阅同步'); }, [list.data]);
  const synchronize = async () => {
    setSyncBusy(true); setMessage('');
    try { await post('/workshop/subscriptions/sync', steamId.trim() ? { steamId: steamId.trim() } : {}); sync.reload(); auth.reload(); }
    catch (error) { setMessage(error instanceof Error ? error.message : '同步失败'); }
    finally { setSyncBusy(false); }
  };
  const download = async (id: string) => {
    setBusyId(id);
    try { await post(`/wallpapers/${id}/download`); list.reload(); }
    catch (error) { setMessage(error instanceof Error ? error.message : '下载失败'); }
    finally { setBusyId(''); }
  };
  const maxPage = Math.max(1, Math.ceil((list.data?.total || 0) / 24));
  const goToPage = (next: number) => {
    if (next === page || next < 1 || next > maxPage) return;
    window.scrollTo(0, 0); setPage(next);
  };
  const changeTypes = (values: WallpaperType[]) => { setTypes(values); setPage(1); };
  const changeRatings = (values: ContentRating[]) => { setRatings(values); setPage(1); };
  return <section aria-busy={list.loading}>
    <div className="page-heading"><div><h1>订阅同步</h1><p>同步 Wallpaper Engine 订阅清单，按需筛选并下载，不会自动下载全部项目。</p></div></div>
    <article className="settings-card cut-panel subscription-controls">
      <div className="subscription-main"><label>SteamID64<input inputMode="numeric" autoComplete="off" value={steamId} onChange={(event) => setSteamId(event.target.value)} placeholder="填写后同步并保存；留空使用已保存值"/></label><button className="btn-cut" disabled={syncBusy || sync.data?.status === 'running'} onClick={() => void synchronize()}>同步订阅列表</button></div>
      <div className="subscription-status"><span>同步状态：<strong>{syncLabel(sync.data)}</strong></span><span>最近同步：{sync.data?.updatedAt ? new Date(sync.data.updatedAt).toLocaleString() : '—'}</span>{sync.data?.status === 'running' && <span>已处理 {sync.data.synced} / {sync.data.total || '…'} 项</span>}</div>
      {message && <p className="error-text" role="alert">{message}</p>}
    </article>
    <div className="toolbar-panel cut-panel">
      <div className="filters"><input placeholder="筛选订阅标题或 ID" aria-label="筛选订阅标题或 ID" value={q} onChange={(event) => { setQ(event.target.value); setPage(1); }}/><MultiSelectFilter label="类型" options={typeOptions} selected={types} onChange={changeTypes}/><MultiSelectFilter label="内容分级" options={ratingOptions} selected={ratings} onChange={changeRatings}/></div>
      <div className="grid-toolbar"><span className="grid-summary">{list.data ? `共 ${list.data.total} 项订阅` : '订阅列表'}</span><DensityControl value={density} onChange={setDensity}/></div>
    </div>
    {list.error && <div className="error-state">{list.error}<button className="text-button" onClick={list.reload}>重试</button></div>}
    {list.loading && list.data && <div className="inline-loading" role="status">正在更新订阅列表…</div>}
    {list.loading && !list.data ? <SkeletonGrid label="正在读取订阅列表…"/> : <div className={`wallpaper-grid${density === 'compact' ? ' is-compact' : ''}${list.loading ? ' is-loading' : ''}`}>{list.data?.items.map((wallpaper) => {
      const item = { ...wallpaper, metadataJson: wallpaper.metadataJson as Record<string, unknown>, localStatus: wallpaper.status, previewContentType: null };
      return <WallpaperCard key={wallpaper.workshopId} item={item} mode="subscription" fileSizeBytes={wallpaper.fileSizeBytes} onFavoriteChange={list.reload} onDownload={(id) => void download(id)} downloading={busyId === wallpaper.workshopId}/>;
    })}</div>}
    {!list.loading && !list.error && list.data && !list.data.items.length && <div className="empty-state">暂无订阅项目，请先同步。</div>}
    <Pagination page={page} pageSize={24} total={list.data?.total || 0} loading={list.loading} onPageChange={goToPage}/>
  </section>;
}

function syncLabel(sync?: SyncState | null) { return sync?.status === 'running' ? '同步中' : sync?.status === 'succeeded' ? `成功，共 ${sync.total} 项` : sync?.status === 'failed' ? sync.message || '同步失败' : '尚未同步'; }
