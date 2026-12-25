import { useEffect, useState } from 'react';
import type { Favorite, Page } from '@wallpaper-manager/contracts';
import { api } from '../api';
import { useRemote } from '../hooks';
import { WallpaperCard } from '../components/WallpaperCard';
import { Pagination } from '../components/Pagination';
import { DensityControl, useGridDensity } from '../components/GridDensity';
import { rememberDetailSequence } from '../features/detail/navigation';
import { SkeletonGrid } from '../components/SkeletonGrid';

export function FavoritesPage() {
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);
  const [density, setDensity] = useGridDensity();
  const { data, error, loading, reload } = useRemote<Page<Favorite>>(() => {
    const params = new URLSearchParams({ q, page: String(page), pageSize: '24' });
    return api(`/favorites?${params}`);
  }, [q, page]);
  const maxPage = Math.max(1, Math.ceil((data?.total || 0) / 24));
  useEffect(() => { if (data && page > maxPage) goToPage(maxPage); }, [data, page, maxPage]);
  useEffect(() => { if (data?.items.length) rememberDetailSequence(data.items.map((item) => item.workshopId), '/favorites', '返回我的收藏'); }, [data]);
  const goToPage = (next: number) => { if (next !== page) setPage(next); };
  return <section aria-busy={loading}>
    <div className="page-heading"><div><h1>我的收藏</h1><p>收藏的工坊项目，与下载状态互不影响。</p></div></div>
    <div className="toolbar-panel cut-panel"><div className="filters"><input placeholder="筛选标题或 ID" aria-label="筛选标题或 ID" value={q} onChange={(event) => { setQ(event.target.value); setPage(1); }}/></div><div className="grid-toolbar"><span className="grid-summary">{data ? `共 ${data.total} 项收藏` : '收藏列表'}</span><DensityControl value={density} onChange={setDensity}/></div></div>
    {error && <div className="error-state">{error}<button className="text-button" onClick={reload}>重试</button></div>}
    {loading && data && <div className="inline-loading" role="status">正在更新收藏…</div>}
    {loading && !data ? <SkeletonGrid label="正在读取收藏…"/> : <div className={`wallpaper-grid${density === 'compact' ? ' is-compact' : ''}${loading ? ' is-loading' : ''}`}>{data?.items.map((fav) => { const item = { ...fav, description: null, subscribed: false, favorited: true, previewContentType: null, metadataJson: {}, localStatus: 'not_downloaded' as const }; return <WallpaperCard key={fav.workshopId} item={item} mode="favorites" onFavoriteChange={reload}/>; })}</div>}
    {!loading && !error && data && !data.items.length ? <div className="empty-state">还没有收藏的壁纸。</div> : null}
    <Pagination page={page} pageSize={24} total={data?.total || 0} loading={loading} onPageChange={goToPage}/>
  </section>;
}
