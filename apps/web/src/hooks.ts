import { useCallback, useEffect, useState } from 'react';

const remoteCache = new Map<string, unknown>();
const maxCacheEntries = 50;

export function clearRemoteCache(): void { remoteCache.clear(); }

function cachedFor<T>(key: string): T | undefined {
  return key && remoteCache.has(key) ? remoteCache.get(key) as T : undefined;
}

export function useRemote<T>(load: (signal: AbortSignal) => Promise<T>, dependencies: unknown[] = [], pollMs = 0, cacheKey = '') {
  const [state, setState] = useState<{ key: string; data: T | null; error: string; loading: boolean }>(() => {
    const cached = cachedFor<T>(cacheKey);
    return { key: cacheKey, data: cached ?? null, error: '', loading: cached === undefined };
  });
  const [revision, setRevision] = useState(0);
  const reload = useCallback(() => setRevision((value) => value + 1), []);
  const keyChanged = state.key !== cacheKey;
  const nextCached = keyChanged ? cachedFor<T>(cacheKey) : undefined;
  const data = keyChanged ? (nextCached ?? null) : state.data;
  const error = keyChanged ? '' : state.error;
  const loading = keyChanged ? nextCached === undefined : state.loading;

  useEffect(() => {
    let alive = true;
    let running = false;
    const controller = new AbortController();
    const run = () => {
      if (!alive || controller.signal.aborted || running) return;
      running = true;
      const cached = cachedFor<T>(cacheKey);
      if (cached !== undefined) {
        setState((prev) => prev.key === cacheKey && prev.data === cached && !prev.loading ? prev : { key: cacheKey, data: cached, error: prev.key === cacheKey ? prev.error : '', loading: false });
      } else {
        setState((prev) => prev.key === cacheKey && prev.data !== null ? { ...prev, loading: false } : { key: cacheKey, data: null, error: '', loading: true });
      }
      load(controller.signal).then((value) => {
        if (!alive || controller.signal.aborted) return;
        if (cacheKey) {
          if (!remoteCache.has(cacheKey) && remoteCache.size >= maxCacheEntries) remoteCache.delete(remoteCache.keys().next().value!);
          remoteCache.set(cacheKey, value);
        }
        setState({ key: cacheKey, data: value, error: '', loading: false });
      }).catch((reason) => {
        if (!alive || controller.signal.aborted || reason?.name === 'AbortError') return;
        setState((prev) => ({ key: cacheKey, data: prev.key === cacheKey ? prev.data : (cached ?? null), error: reason?.message || '加载失败', loading: false }));
      }).finally(() => { running = false; });
    };
    run();
    const timer = pollMs ? window.setInterval(run, pollMs) : 0;
    return () => { alive = false; controller.abort(); if (timer) clearInterval(timer); };
  }, [cacheKey, ...dependencies, revision]);
  return { data, error, loading, reload };
}
