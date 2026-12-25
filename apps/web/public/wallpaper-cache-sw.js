const cacheName = 'wallpaper-asset-cache-v2';
const legacyCachePrefixes = ['wallpaper-video-cache-v1-', 'wallpaper-resources-'];
const legacyDatabaseName = 'wallpaper-video-cache-v1';
const databaseName = 'wallpaper-resource-cache-v2';
const maxSingleFileBytes = 512 * 1024 * 1024;
const fillTimeoutMs = 5 * 60 * 1000;

let enabled = false;
let generation = 0;
const versions = new Map();
const metaByUrl = new Map();
const backgroundTasks = new Map();
const dirty = new Map();
let flushTimer = null;
let flushChain = Promise.resolve();
let dbPromise = null;
let budgetCache = { bytes: 2 * 1024 * 1024 * 1024, at: 0 };

self.addEventListener('install', () => { void self.skipWaiting(); });
self.addEventListener('activate', (event) => {
  event.waitUntil((async () => {
    const names = await caches.keys();
    await Promise.all(names.filter((name) => name !== cacheName && legacyCachePrefixes.some((prefix) => name.startsWith(prefix))).map((name) => caches.delete(name)));
    await new Promise((resolve) => {
      const request = indexedDB.deleteDatabase(legacyDatabaseName);
      request.onsuccess = () => resolve();
      request.onerror = () => resolve();
      request.onblocked = () => resolve();
    });
    await self.clients.claim();
  })());
});

function getDb() {
  if (!dbPromise) {
    dbPromise = new Promise((resolve, reject) => {
      const request = indexedDB.open(databaseName, 1);
      request.onupgradeneeded = () => {
        const db = request.result;
        if (!db.objectStoreNames.contains('state')) db.createObjectStore('state');
      };
      request.onsuccess = () => {
        const db = request.result;
        db.onversionchange = () => { db.close(); dbPromise = null; };
        resolve(db);
      };
      request.onerror = () => { dbPromise = null; reject(request.error); };
      request.onblocked = () => { dbPromise = null; reject(new Error('浏览器缓存数据库被占用')); };
    });
  }
  return dbPromise;
}

function writeStates(entriesToWrite) {
  return getDb().then((db) => new Promise((resolve, reject) => {
    const transaction = db.transaction('state', 'readwrite');
    const store = transaction.objectStore('state');
    for (const [key, value] of entriesToWrite) {
      if (value === null) store.delete(key);
      else store.put(value, key);
    }
    transaction.oncomplete = () => resolve();
    transaction.onerror = () => reject(transaction.error);
    transaction.onabort = () => reject(transaction.error || new Error('写入缓存状态被中止'));
  }));
}

function clearStateStore() {
  return getDb().then((db) => new Promise((resolve, reject) => {
    const transaction = db.transaction('state', 'readwrite');
    transaction.objectStore('state').clear();
    transaction.oncomplete = () => resolve();
    transaction.onerror = () => reject(transaction.error);
    transaction.onabort = () => reject(transaction.error || new Error('清空缓存状态被中止'));
  }));
}

async function flushDirty() {
  if (!dirty.size) return;
  const batch = [...dirty.entries()];
  for (const [key] of batch) dirty.delete(key);
  try {
    await writeStates(batch);
  } catch {
    for (const [key, value] of batch) if (!dirty.has(key)) dirty.set(key, value);
  }
}

function scheduleFlush() {
  if (flushTimer) return;
  flushTimer = setTimeout(() => {
    flushTimer = null;
    flushChain = flushChain.then(flushDirty, flushDirty);
  }, 800);
}

function flushNow() {
  if (flushTimer) { clearTimeout(flushTimer); flushTimer = null; }
  flushChain = flushChain.then(flushDirty, flushDirty);
  return flushChain;
}

const stateReady = (async () => {
  const db = await getDb();
  const [keys, values] = await new Promise((resolve, reject) => {
    const store = db.transaction('state', 'readonly').objectStore('state');
    const keyRequest = store.getAllKeys();
    const valueRequest = store.getAll();
    const transaction = store.transaction;
    transaction.oncomplete = () => resolve([keyRequest.result, valueRequest.result]);
    transaction.onerror = () => reject(transaction.error);
    transaction.onabort = () => reject(transaction.error || new Error('读取缓存状态被中止'));
  });
  const staleKeys = [];
  for (let index = 0; index < keys.length; index++) {
    const key = String(keys[index]);
    const value = values[index];
    if (key === 'enabled') enabled = value === true;
    else if (key === 'generation') generation = Number(value) || 0;
    else if (key.startsWith('version:')) {
      if (typeof value === 'string' && value) versions.set(key.slice(8), value);
      else staleKeys.push(key);
    } else if (key.startsWith('entry:')) {
      if (value && typeof value.url === 'string' && value.url) metaByUrl.set(value.url, value);
      else staleKeys.push(key);
    } else staleKeys.push(key);
  }
  const cache = await caches.open(cacheName);
  const cachedRequests = await cache.keys();
  const present = new Set();
  for (const cachedRequest of cachedRequests) {
    if (metaByUrl.has(cachedRequest.url)) present.add(cachedRequest.url);
    else await cache.delete(cachedRequest.url);
  }
  for (const [url] of metaByUrl) {
    if (!present.has(url)) {
      metaByUrl.delete(url);
      dirty.set(`entry:${url}`, null);
    }
  }
  if (staleKeys.length) await writeStates(staleKeys.map((key) => [key, null]));
  await flushDirty();
})().catch(() => undefined);

async function cacheBudget() {
  if (Date.now() - budgetCache.at < 60000) return budgetCache.bytes;
  let bytes = 2 * 1024 * 1024 * 1024;
  try {
    const estimate = await navigator.storage.estimate();
    if (estimate.quota && estimate.quota > 0) {
      bytes = Math.max(100 * 1024 * 1024, Math.min(2 * 1024 * 1024 * 1024, Math.floor(estimate.quota * 0.4)));
    }
  } catch { }
  budgetCache = { bytes, at: Date.now() };
  return bytes;
}

function resourceKey(rawUrl) {
  const url = new URL(rawUrl);
  url.searchParams.delete('wm-video-cache');
  return url.toString();
}

function decorate(response, cacheStatus) {
  const headers = new Headers(response.headers);
  headers.set('X-Wallpaper-Cache', cacheStatus);
  const bodyAllowed = response.status !== 204 && response.status !== 205 && response.status !== 304;
  return new Response(bodyAllowed ? response.body : null, { status: response.status, statusText: response.statusText, headers });
}

async function ranged(response, range, cacheStatus) {
  if (!range || response.status !== 200) return decorate(response, cacheStatus);
  const match = /^bytes=(\d*)-(\d*)$/.exec(range.trim());
  if (!match || (!match[1] && !match[2])) return decorate(response, cacheStatus);
  const blob = await response.blob();
  const total = blob.size;
  if (!total) return new Response(null, { status: 416, headers: { 'Content-Range': `bytes */0`, 'X-Wallpaper-Cache': cacheStatus } });
  let start = 0;
  let end = total - 1;
  if (!match[1]) start = Math.max(0, total - Number(match[2]));
  else start = Number(match[1]);
  if (match[2] && match[1]) end = Math.min(Number(match[2]), end);
  if (!Number.isSafeInteger(start) || start > end || start >= total) {
    return new Response(null, { status: 416, headers: { 'Content-Range': `bytes */${total}`, 'X-Wallpaper-Cache': cacheStatus } });
  }
  const headers = new Headers(response.headers);
  headers.set('Content-Range', `bytes ${start}-${end}/${total}`);
  headers.set('Content-Length', String(end - start + 1));
  headers.set('Accept-Ranges', 'bytes');
  headers.delete('Content-Encoding');
  headers.set('X-Wallpaper-Cache', cacheStatus);
  return new Response(blob.slice(start, end + 1), { status: 206, statusText: 'Partial Content', headers });
}

async function evictOverflow(protectedUrl) {
  const budget = await cacheBudget();
  let total = 0;
  for (const meta of metaByUrl.values()) total += Number(meta.bytes) || 0;
  if (total <= budget) return;
  const cache = await caches.open(cacheName);
  const victims = [...metaByUrl.values()]
    .filter((meta) => meta.url !== protectedUrl)
    .sort((a, b) => (a.lastUsed || 0) - (b.lastUsed || 0));
  for (const victim of victims) {
    if (total <= budget) break;
    await cache.delete(victim.url);
    metaByUrl.delete(victim.url);
    dirty.set(`entry:${victim.url}`, null);
    total -= Number(victim.bytes) || 0;
  }
  scheduleFlush();
}

function cancelTasks(predicate) {
  for (const task of backgroundTasks.values()) {
    if (predicate(task)) task.controller.abort();
  }
}

function ensureBackgroundFill(workshopId, version, taskGeneration, urlKey) {
  const taskKey = `${workshopId}|${version}|${urlKey}`;
  const existing = backgroundTasks.get(taskKey);
  if (existing) return existing.promise;
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), fillTimeoutMs);
  const promise = (async () => {
    try {
      const response = await fetch(urlKey, { method: 'GET', credentials: 'same-origin', cache: 'default', signal: controller.signal });
      if (!response.ok || response.status !== 200 || !response.body) return;
      const budget = await cacheBudget();
      const maxFileBytes = Math.min(Math.floor(budget / 2), maxSingleFileBytes);
      const declaredHeader = response.headers.get('content-length');
      const declared = declaredHeader === null ? null : Number(declaredHeader);
      if (declared !== null && Number.isFinite(declared) && declared > maxFileBytes) return;
      const storedHeaders = new Headers(response.headers);
      storedHeaders.delete('content-encoding');
      storedHeaders.delete('content-length');
      storedHeaders.delete('transfer-encoding');
      let received = 0;
      const countStream = new TransformStream({
        transform(chunk, streamController) {
          received += chunk.byteLength;
          if (received > maxFileBytes) {
            controller.abort();
            streamController.error(new Error('文件超过单文件缓存上限'));
            return;
          }
          streamController.enqueue(chunk);
        },
      });
      const body = response.body.pipeThrough(countStream);
      const cache = await caches.open(cacheName);
      await cache.put(urlKey, new Response(body, { status: 200, statusText: response.statusText, headers: storedHeaders }));
      if (controller.signal.aborted || taskGeneration !== generation || !enabled || versions.get(workshopId) !== version) {
        await cache.delete(urlKey);
        const stale = metaByUrl.get(urlKey);
        if (stale && stale.version !== versions.get(workshopId)) {
          metaByUrl.delete(urlKey);
          dirty.set(`entry:${urlKey}`, null);
          scheduleFlush();
        }
        return;
      }
      const meta = { url: urlKey, bytes: received, version, lastUsed: Date.now() };
      metaByUrl.set(urlKey, meta);
      dirty.set(`entry:${urlKey}`, meta);
      scheduleFlush();
      await evictOverflow(urlKey);
    } catch {
    } finally {
      clearTimeout(timer);
    }
  })();
  const record = { promise, controller, workshopId, version };
  backgroundTasks.set(taskKey, record);
  promise.then(() => { if (backgroundTasks.get(taskKey) === record) backgroundTasks.delete(taskKey); }, () => { if (backgroundTasks.get(taskKey) === record) backgroundTasks.delete(taskKey); });
  return promise;
}

async function serveResource(event, workshopId) {
  const request = event.request;
  await stateReady;
  const version = versions.get(workshopId) || '';
  if (!enabled || !version) return fetch(request);
  const key = resourceKey(request.url);
  const range = request.headers.get('range');
  const cache = await caches.open(cacheName);
  const meta = metaByUrl.get(key);
  if (meta && meta.version === version) {
    const cached = await cache.match(key, { ignoreVary: true });
    if (cached) {
      meta.lastUsed = Date.now();
      dirty.set(`entry:${key}`, meta);
      scheduleFlush();
      return ranged(cached, range, 'HIT');
    }
    metaByUrl.delete(key);
    dirty.set(`entry:${key}`, null);
    scheduleFlush();
  }
  const taskGeneration = generation;
  const fillPromise = ensureBackgroundFill(workshopId, version, taskGeneration, key);
  try { event.waitUntil(fillPromise.catch(() => undefined)); } catch { }
  try {
    const response = await fetch(request);
    return decorate(response, 'MISS');
  } catch (error) {
    const fallback = await cache.match(key, { ignoreVary: true });
    if (fallback) return ranged(fallback, range, 'HIT');
    throw error;
  }
}

self.addEventListener('fetch', (event) => {
  if (event.request.method !== 'GET') return;
  const url = new URL(event.request.url);
  const match = /^\/api\/wallpapers\/(\d+)\/resources(?:\/|$)/.exec(url.pathname);
  if (url.origin === self.location.origin && match) event.respondWith(serveResource(event, match[1]));
});

async function usage() {
  await stateReady;
  let bytes = 0;
  for (const meta of metaByUrl.values()) bytes += Number(meta.bytes) || 0;
  return { bytes, entries: metaByUrl.size };
}

self.addEventListener('message', (event) => {
  const respond = async () => {
    try {
      await stateReady;
      if (event.data?.type === 'wm-cache-enabled') {
        const next = Boolean(event.data.enabled);
        if (next !== enabled) {
          enabled = next;
          generation += 1;
          dirty.set('enabled', next);
          dirty.set('generation', generation);
          if (!next) cancelTasks(() => true);
        }
        await flushNow();
        event.ports[0]?.postMessage({ ok: true, enabled });
        return;
      }
      if (event.data?.type === 'wm-cache-prepare') {
        const workshopId = String(event.data.workshopId || '');
        const version = String(event.data.version || '');
        if (!/^\d+$/.test(workshopId) || !version || version.length > 128) throw new Error('壁纸版本信息无效');
        if (versions.get(workshopId) !== version) {
          versions.set(workshopId, version);
          dirty.set(`version:${workshopId}`, version);
          cancelTasks((task) => task.workshopId === workshopId && task.version !== version);
        }
        await flushNow();
        event.ports[0]?.postMessage({ ok: true });
        return;
      }
      if (event.data?.type === 'wm-cache-cancel') {
        const workshopId = String(event.data.workshopId || '');
        const version = event.data.version ? String(event.data.version) : '';
        if (workshopId) cancelTasks((task) => task.workshopId === workshopId && (!version || task.version === version));
        event.ports[0]?.postMessage({ ok: true });
        return;
      }
      if (event.data?.type === 'wm-cache-clear') {
        generation += 1;
        cancelTasks(() => true);
        dirty.clear();
        if (flushTimer) { clearTimeout(flushTimer); flushTimer = null; }
        metaByUrl.clear();
        const retainedState = [['enabled', enabled], ['generation', generation], ...[...versions].map(([id, value]) => [`version:${id}`, value])];
        flushChain = flushChain.then(async () => {
          await clearStateStore();
          await writeStates(retainedState);
        }, async () => {
          await clearStateStore();
          await writeStates(retainedState);
        });
        await flushChain;
        const names = await caches.keys();
        await Promise.all(names.filter((name) => name === cacheName || legacyCachePrefixes.some((prefix) => name.startsWith(prefix))).map((name) => caches.delete(name)));
        event.ports[0]?.postMessage({ ok: true });
        return;
      }
      if (event.data?.type === 'wm-cache-usage') {
        event.ports[0]?.postMessage(await usage());
        return;
      }
      throw new Error('未知缓存操作');
    } catch (error) {
      event.ports[0]?.postMessage({ error: error instanceof Error ? error.message : '浏览器缓存操作失败' });
    }
  };
  event.waitUntil(respond());
});
