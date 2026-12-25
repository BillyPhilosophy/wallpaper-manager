import { FormEvent, useEffect, useRef, useState } from 'react';
import type { WorkshopSearchResult } from '@wallpaper-manager/contracts';
import { api, post } from '../api';
import { useRemote } from '../hooks';
import { MultiSelectFilter } from '../components/MultiSelectFilter';
import { WallpaperCard } from '../components/WallpaperCard';
import { SortMenu } from '../components/SortMenu';
import { Icon } from '../components/Icon';
import { Pagination } from '../components/Pagination';
import { DensityControl, useGridDensity } from '../components/GridDensity';
import { cachedSearch, invalidateSearch, ratingOptions, saveSearchSession, searchKey, searchSession, sortOptions, typeOptions, type SearchRating, type SearchSort, type SearchType } from '../features/search/session';
import { contentFilterEnabled } from '../features/content-filter';
import { rememberDetailSequence } from '../features/detail/navigation';
import { SkeletonGrid } from '../components/SkeletonGrid';

export function SearchPage() {
  const contentFilter = contentFilterEnabled();
  const availableRatingOptions = contentFilter ? ratingOptions.filter((option) => option.value !== 'mature') : ratingOptions;
  const initialRatings = contentFilter ? searchSession.ratings.filter((value) => value !== 'mature') : searchSession.ratings;
  const [input, setInput] = useState(searchSession.input);
  const [query, setQuery] = useState(searchSession.query);
  const [page, setPage] = useState(searchSession.page);
  const [types, setTypes] = useState<SearchType[]>(searchSession.types);
  const [ratings, setRatings] = useState<SearchRating[]>(initialRatings);
  const [sort, setSort] = useState<SearchSort>(searchSession.sort);
  const [busy, setBusy] = useState('');
  const [density, setDensity] = useGridDensity();
  const key = searchKey(query, page, types, ratings, sort);
  const [requestKey, setRequestKey] = useState(key);
  useEffect(() => {
    const timer = window.setTimeout(() => setRequestKey(key), 300);
    return () => window.clearTimeout(timer);
  }, [key]);
  const [requestedQuery, requestedPage, requestedTypes, requestedRatings, requestedSort] = JSON.parse(requestKey) as [string, number, SearchType[], SearchRating[], SearchSort];
  const { data, error, loading, reload } = useRemote<WorkshopSearchResult>(() => {
    if (!requestedTypes.length || !requestedRatings.length) return Promise.resolve({ items: [], cursor: null, total: 0 });
    const params = new URLSearchParams({ q: requestedQuery, page: String(requestedPage), pageSize: '20', sort: requestedSort });
    if (requestedTypes.length < typeOptions.length) params.set('type', requestedTypes.join(','));
    if (requestedRatings.length < ratingOptions.length) params.set('rating', requestedRatings.join(','));
    return cachedSearch(requestKey, () => api(`/workshop/search?${params}`));
  }, [requestKey]);
  const maxPage = Math.max(1, Math.ceil((data?.total || 0) / 20));
  useEffect(() => { if (data && page > maxPage) goToPage(maxPage); }, [data, page, maxPage]);
  useEffect(() => { if (data?.items.length) rememberDetailSequence(data.items.map((item) => item.workshopId), '/', '返回工坊搜索'); }, [data]);
  const pendingScrollRestore = useRef(true);
  const restoreScrollY = useRef(searchSession.scrollY);
  useEffect(() => {
    let navigating = false;
    let previousY = window.scrollY;
    let topTimer: number | null = null;
    const clearTopTimer = () => { if (topTimer !== null) { window.clearTimeout(topTimer); topTimer = null; } };
    const rememberScroll = () => {
      const currentY = window.scrollY;
      const jumpedToTop = previousY > 100 && currentY === 0;
      previousY = currentY;
      if (navigating || pendingScrollRestore.current) return;
      if (jumpedToTop) {
        clearTopTimer();
        topTimer = window.setTimeout(() => {
          topTimer = null;
          if (!navigating && !pendingScrollRestore.current && window.scrollY === 0) { searchSession.scrollY = 0; saveSearchSession(); }
        }, 120);
        return;
      }
      clearTopTimer();
      searchSession.scrollY = currentY; saveSearchSession();
    };
    const prepareNavigation = () => { navigating = true; clearTopTimer(); };
    const click = (event: MouseEvent) => { if (event.target instanceof Element && event.target.closest('a')) prepareNavigation(); };
    window.addEventListener('scroll', rememberScroll, { passive: true });
    window.addEventListener('popstate', prepareNavigation);
    document.addEventListener('click', click, true);
    return () => {
      clearTopTimer();
      window.removeEventListener('scroll', rememberScroll);
      window.removeEventListener('popstate', prepareNavigation);
      document.removeEventListener('click', click, true);
    };
  }, []);
  useEffect(() => {
    if (loading || !pendingScrollRestore.current) return;
    const frame = requestAnimationFrame(() => {
      pendingScrollRestore.current = false;
      if (restoreScrollY.current > 0) window.scrollTo(0, restoreScrollY.current);
    });
    return () => cancelAnimationFrame(frame);
  }, [loading]);
  const refresh = () => { invalidateSearch(requestKey); reload(); };
  const download = async (id: string) => { setBusy(id); try { await post(`/wallpapers/${id}/download`); refresh(); } catch (error) { alert(error instanceof Error ? error.message : '下载失败'); } finally { setBusy(''); } };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    const nextQuery = input.trim();
    const nextKey = searchKey(nextQuery, 1, types, ratings, sort);
    searchSession.query = nextQuery; searchSession.page = 1; saveSearchSession();
    if (nextKey === requestKey) refresh();
    setRequestKey(nextKey); setPage(1); setQuery(nextQuery);
  };
  const goToPage = (next: number) => {
    if (next === page) return;
    searchSession.page = next; saveSearchSession();
    setPage(next); setRequestKey(searchKey(query, next, types, ratings, sort));
  };
  const changeTypes = (values: SearchType[]) => { searchSession.types = values; searchSession.page = 1; saveSearchSession(); setTypes(values); setPage(1); };
  const changeRatings = (values: SearchRating[]) => { searchSession.ratings = values; searchSession.page = 1; saveSearchSession(); setRatings(values); setPage(1); };
  const changeSort = (value: SearchSort) => { searchSession.sort = value; searchSession.page = 1; saveSearchSession(); setSort(value); setPage(1); };
  return <section aria-busy={loading}>
    <div className="page-heading"><div><h1>发现下一张壁纸</h1><p>搜索 Steam 创意工坊，按需下载到本地共享壁纸库。</p></div></div>
    <div className="toolbar-panel cut-panel search-toolbar">
      <div className="toolbar-primary"><form className="search-bar cut-panel cut-panel-search" data-glass-target="search" onSubmit={submit}><input value={input} onChange={(event) => { searchSession.input = event.target.value; saveSearchSession(); setInput(event.target.value); }} placeholder="搜索壁纸、场景或艺术家…" aria-label="搜索工坊"/><button className="search-submit btn-cut" aria-label="搜索"><Icon name="search" size={18}/><span>搜索</span></button></form><DensityControl value={density} onChange={setDensity}/></div>
      <div className="filters"><MultiSelectFilter label="类型" options={typeOptions} selected={types} onChange={changeTypes}/><MultiSelectFilter label="内容分级" options={availableRatingOptions} selected={ratings} onChange={changeRatings}/><SortMenu options={sortOptions} value={sort} onChange={changeSort}/></div>
    </div>
    {contentFilter && <p className="filter-notice">内容过滤已开启：不显示成人和未分级内容，可在设置中关闭。</p>}
    {error && <div className="error-state">{error}<button className="text-button" onClick={refresh}>重试</button></div>}
    {loading && data && <div className="inline-loading" role="status">正在更新搜索结果…</div>}
    {loading && !data ? <SkeletonGrid label="正在连接 Steam 创意工坊…"/> : <div className={`wallpaper-grid${density === 'compact' ? ' is-compact' : ''}${loading ? ' is-loading' : ''}`}>{data?.items.map((item) => <WallpaperCard key={item.workshopId} item={item} mode="search" onFavoriteChange={refresh} onDownload={(id) => void download(id)} downloading={busy === item.workshopId}/>)}</div>}
    {!loading && data && !data.items.length && <div className="empty-state">没有找到匹配的壁纸。</div>}
    <Pagination page={page} pageSize={20} total={data?.total || 0} loading={loading} onPageChange={goToPage}/>
  </section>;
}
