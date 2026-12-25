import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import type { AuthorWorksPage } from '@wallpaper-manager/contracts';
import { api, post } from '../api';
import { useRemote } from '../hooks';
import { MultiSelectFilter } from '../components/MultiSelectFilter';
import { WallpaperCard } from '../components/WallpaperCard';
import { Icon } from '../components/Icon';
import { Pagination } from '../components/Pagination';
import { DensityControl, useGridDensity } from '../components/GridDensity';
import { ratingOptions, typeOptions, type SearchRating, type SearchType } from '../features/search/session';
import { contentFilterEnabled } from '../features/content-filter';
import { rememberDetailSequence } from '../features/detail/navigation';
import { SkeletonGrid } from '../components/SkeletonGrid';

export function AuthorPage() {
  const { steamId = '' } = useParams();
  const contentFilter = contentFilterEnabled();
  const availableRatingOptions = contentFilter ? ratingOptions.filter((option) => option.value !== 'mature') : ratingOptions;
  const [page, setPage] = useState(1);
  const [types, setTypes] = useState<SearchType[]>(typeOptions.map((option) => option.value));
  const [ratings, setRatings] = useState<SearchRating[]>(availableRatingOptions.map((option) => option.value));
  const [busy, setBusy] = useState('');
  const [density, setDensity] = useGridDensity();
  const { data, error, loading, reload } = useRemote<AuthorWorksPage>(() => {
    const params = new URLSearchParams({ page: String(page), pageSize: '20' });
    if (types.length < typeOptions.length) params.set('type', types.join(','));
    if (ratings.length < ratingOptions.length) params.set('rating', ratings.join(','));
    return api(`/workshop/authors/${steamId}/files?${params}`);
  }, [steamId, page, types, ratings]);
  const maxPage = Math.max(1, Math.ceil((data?.total || 0) / 20));

  useEffect(() => { setPage(1); }, [steamId]);
  useEffect(() => { if (data && page > maxPage) goToPage(maxPage); }, [data, page, maxPage]);
  useEffect(() => { if (data?.items.length) rememberDetailSequence(data.items.map((item) => item.workshopId), `/author/${steamId}`, '返回作者作品'); }, [data, steamId]);

  const goToPage = (next: number) => {
    if (next === page || next < 1 || next > maxPage) return;
    window.scrollTo(0, 0); setPage(next);
  };
  const changeTypes = (values: SearchType[]) => { setTypes(values); setPage(1); };
  const changeRatings = (values: SearchRating[]) => { setRatings(values); setPage(1); };
  const download = async (id: string) => {
    setBusy(id);
    try { await post(`/wallpapers/${id}/download`); reload(); }
    catch (error) { alert(error instanceof Error ? error.message : '下载失败'); }
    finally { setBusy(''); }
  };

  return <section aria-busy={loading}>
    <Link className="back-link" to="/">← 返回工坊搜索</Link>
    <div className="author-summary">
      {data?.author.avatarUrl ? <img src={data.author.avatarUrl} alt="" className="author-avatar" crossOrigin="anonymous"/> : <span className="author-avatar-placeholder"><Icon name="monitor" size={26}/></span>}
      <div><h1>{data?.author.name || '壁纸作者'}</h1><p>共 {data?.total ?? '…'} 项 Wallpaper Engine 作品</p></div>
      {data?.author.profileUrl && <a className="button-link secondary author-steam-link" href={data.author.profileUrl} target="_blank" rel="noopener noreferrer">Steam 主页</a>}
    </div>
    <div className="toolbar-panel cut-panel"><div className="filters"><MultiSelectFilter label="类型" options={typeOptions} selected={types} onChange={changeTypes}/><MultiSelectFilter label="内容分级" options={availableRatingOptions} selected={ratings} onChange={changeRatings}/></div><div className="grid-toolbar"><span className="grid-summary">作者作品</span><DensityControl value={density} onChange={setDensity}/></div></div>
    {contentFilter && <p className="filter-notice">内容过滤已开启：不显示成人和未分级内容，可在设置中关闭。</p>}
    {error && <div className="error-state">{error}<button className="text-button" onClick={reload}>重试</button></div>}
    {loading && data && <div className="inline-loading" role="status">正在更新作者作品…</div>}
    {loading && !data ? <SkeletonGrid label="正在读取作者作品…"/> : <div className={`wallpaper-grid${density === 'compact' ? ' is-compact' : ''}${loading ? ' is-loading' : ''}`}>{data?.items.map((item) => <WallpaperCard key={item.workshopId} item={item} mode="author" onFavoriteChange={reload} onDownload={(id) => void download(id)} downloading={busy === item.workshopId}/>)}</div>}
    {!loading && data && !data.items.length && <div className="empty-state">该作者没有符合条件的公开作品。</div>}
    <Pagination page={page} pageSize={20} total={data?.total || 0} loading={loading} onPageChange={goToPage}/>
  </section>;
}
