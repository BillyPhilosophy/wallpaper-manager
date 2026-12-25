import { expect, test } from '@playwright/test';
import { createServer } from 'node:http';
import { enableCache, expectUsageEntries, fetchResource, swMessage } from './cache-helpers';

test('caches Scene packages and no-store Web HTML plus subresources by path with version isolation', async ({ page }) => {
  const counts = new Map<string, number>();
  const scenePkg = Buffer.from('0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef');
  const webFiles: Record<string, { body: string; type: string }> = {
    'index.html': { body: '<!doctype html><html><head></head><body>web-v1</body></html>', type: 'text/html; charset=utf-8' },
    'app.js': { body: 'console.log("web-v1")', type: 'text/javascript' },
    'style.css': { body: 'body { color: red }', type: 'text/css' },
  };
  const server = createServer((request, response) => {
    const url = new URL(request.url || '', 'http://127.0.0.1');
    const key = url.pathname;
    counts.set(key, (counts.get(key) || 0) + 1);
    if (key === '/api/wallpapers/456/resources/scene.pkg') {
      const range = /^bytes=(\d+)-(\d*)$/.exec(request.headers.range || '');
      if (range) {
        const start = Number(range[1]);
        const end = range[2] ? Math.min(Number(range[2]), scenePkg.length - 1) : scenePkg.length - 1;
        response.writeHead(206, { 'Content-Type': 'application/octet-stream', 'Content-Length': String(end - start + 1), 'Content-Range': `bytes ${start}-${end}/${scenePkg.length}`, 'Cache-Control': 'no-store' }).end(scenePkg.subarray(start, end + 1));
        return;
      }
      response.writeHead(200, { 'Content-Type': 'application/octet-stream', 'Content-Length': String(scenePkg.length), 'Cache-Control': 'no-store' }).end(scenePkg);
      return;
    }
    const webMatch = /^\/api\/wallpapers\/789\/resources\/(.+)$/.exec(key);
    if (webMatch && webFiles[webMatch[1]]) {
      const file = webFiles[webMatch[1]];
      response.writeHead(200, { 'Content-Type': file.type, 'Cache-Control': 'no-store' }).end(file.body);
      return;
    }
    response.writeHead(404).end();
  });
  await new Promise<void>((resolve) => server.listen(3000, '127.0.0.1', resolve));
  try {
    await enableCache(page);
    await swMessage(page, { type: 'wm-cache-prepare', workshopId: '456', version: 'scene-hash-1' });
    await swMessage(page, { type: 'wm-cache-prepare', workshopId: '789', version: 'web-hash-1' });

    const urls = [
      '/api/wallpapers/456/resources/scene.pkg',
      '/api/wallpapers/789/resources/index.html',
      '/api/wallpapers/789/resources/app.js',
      '/api/wallpapers/789/resources/style.css',
    ];
    for (const url of urls) {
      expect(await fetchResource(page, url)).toMatchObject({ status: 200, cache: 'MISS' });
    }
    await expectUsageEntries(page, 4);

    const countsAfterFill = Object.fromEntries(counts);
    const htmlHit = await fetchResource(page, urls[1]);
    expect(htmlHit.cache).toBe('HIT');
    expect(htmlHit.contentType).toContain('text/html');
    expect(htmlHit.body).toContain('web-v1');
    expect((await fetchResource(page, urls[0], 'bytes=4-11'))).toMatchObject({ status: 206, cache: 'HIT', contentRange: 'bytes 4-11/64', body: '456789ab' });
    expect((await fetchResource(page, urls[2])).cache).toBe('HIT');
    expect((await fetchResource(page, urls[3])).cache).toBe('HIT');
    expect(Object.fromEntries(counts)).toEqual(countsAfterFill);

    webFiles['app.js'] = { body: 'console.log("web-v2")', type: 'text/javascript' };
    await swMessage(page, { type: 'wm-cache-prepare', workshopId: '789', version: 'web-hash-2' });
    expect(await fetchResource(page, urls[2])).toMatchObject({ cache: 'MISS', body: 'console.log("web-v2")' });
    await expect.poll(async () => (await fetchResource(page, urls[2])).cache).toBe('HIT');
    expect(await fetchResource(page, urls[2])).toMatchObject({ cache: 'HIT', body: 'console.log("web-v2")' });
    await expect.poll(async () => (await fetchResource(page, urls[1])).cache).toBe('HIT');

    expect(await fetchResource(page, '/api/wallpapers/789/resources/index.html')).toMatchObject({ cache: 'HIT' });
    expect(await fetchResource(page, '/api/wallpapers/456/resources/scene.pkg?wm-video-cache=1', 'bytes=0-3')).toMatchObject({ status: 206, cache: 'HIT', body: '0123' });
  } finally {
    await new Promise<void>((resolve, reject) => server.close((error) => error ? reject(error) : resolve()));
  }
});

test('streams partial previews immediately while background full download runs without duplicate fills', async ({ page }) => {
  const firstHalf = 'A'.repeat(64);
  const secondHalf = 'B'.repeat(64);
  const fullBody = firstHalf + secondHalf;
  let rangeRequests = 0;
  let fullRequests = 0;
  let releaseFill!: () => void;
  const fillGate = new Promise<void>((resolve) => { releaseFill = resolve; });
  let notifyFillStarted!: () => void;
  const fillStarted = new Promise<void>((resolve) => { notifyFillStarted = resolve; });

  const server = createServer(async (request, response) => {
    const url = new URL(request.url || '', 'http://127.0.0.1');
    if (url.pathname !== '/api/wallpapers/555/resources/video.mp4') { response.writeHead(404).end(); return; }
    const range = /^bytes=(\d+)-(\d*)$/.exec(request.headers.range || '');
    if (range) {
      rangeRequests += 1;
      const start = Number(range[1]);
      const end = range[2] ? Math.min(Number(range[2]), fullBody.length - 1) : fullBody.length - 1;
      response.writeHead(206, { 'Content-Type': 'video/mp4', 'Content-Length': String(end - start + 1), 'Content-Range': `bytes ${start}-${end}/${fullBody.length}`, 'Cache-Control': 'no-store' }).end(fullBody.slice(start, end + 1));
      return;
    }
    fullRequests += 1;
    notifyFillStarted();
    response.writeHead(200, { 'Content-Type': 'video/mp4', 'Content-Length': String(fullBody.length), 'Cache-Control': 'no-store' });
    response.write(firstHalf);
    await fillGate;
    response.end(secondHalf);
  });
  await new Promise<void>((resolve) => server.listen(3000, '127.0.0.1', resolve));
  try {
    await enableCache(page);
    await swMessage(page, { type: 'wm-cache-prepare', workshopId: '555', version: 'stream-v1' });
    const url = '/api/wallpapers/555/resources/video.mp4';

    const first = fetchResource(page, url, 'bytes=0-63');
    const fastFirst = await Promise.race([
      first,
      new Promise<never>((_, reject) => setTimeout(() => reject(new Error('首次预览被后台完整下载阻塞')), 3000)),
    ]);
    expect(fastFirst).toMatchObject({ status: 206, cache: 'MISS', body: firstHalf });
    await fillStarted;

    const concurrent = await Promise.all([fetchResource(page, url, 'bytes=0-63'), fetchResource(page, url, 'bytes=64-127')]);
    expect(concurrent.every((item) => item.cache === 'MISS' && item.status === 206)).toBe(true);
    expect(fullRequests).toBe(1);
    expect(rangeRequests).toBe(3);

    releaseFill();
    await expectUsageEntries(page, 1);
    const beforeHits = rangeRequests;
    expect(await fetchResource(page, url, 'bytes=64-127')).toMatchObject({ status: 206, cache: 'HIT', contentRange: 'bytes 64-127/128', body: secondHalf });
    expect(await fetchResource(page, url)).toMatchObject({ status: 200, cache: 'HIT', body: fullBody });
    expect(rangeRequests).toBe(beforeHits);
    expect(fullRequests).toBe(1);
  } finally {
    releaseFill();
    await new Promise<void>((resolve, reject) => server.close((error) => error ? reject(error) : resolve()));
  }
});

test('clearing or disabling during an in-flight fill aborts download and never resurrects entries', async ({ page }) => {
  let fullRequests = 0;
  let abortedByClient = 0;
  let releaseFill!: () => void;
  const fillGate = new Promise<void>((resolve) => { releaseFill = resolve; });

  const server = createServer(async (request, response) => {
    const url = new URL(request.url || '', 'http://127.0.0.1');
    if (url.pathname !== '/api/wallpapers/777/resources/video.mp4') { response.writeHead(404).end(); return; }
    if (request.headers.range) {
      response.writeHead(206, { 'Content-Type': 'video/mp4', 'Content-Length': '4', 'Content-Range': 'bytes 0-3/8', 'Cache-Control': 'no-store' }).end('abcd');
      return;
    }
    fullRequests += 1;
    response.writeHead(200, { 'Content-Type': 'video/mp4', 'Content-Length': '8', 'Cache-Control': 'no-store' });
    response.write('abcd');
    response.on('close', () => { if (!response.writableEnded) abortedByClient += 1; });
    await fillGate;
    if (!response.writableEnded) response.end('efgh');
  });
  await new Promise<void>((resolve) => server.listen(3000, '127.0.0.1', resolve));
  try {
    await enableCache(page);
    await swMessage(page, { type: 'wm-cache-prepare', workshopId: '777', version: 'clear-v1' });
    const url = '/api/wallpapers/777/resources/video.mp4';

    expect(await fetchResource(page, url, 'bytes=0-3')).toMatchObject({ cache: 'MISS', body: 'abcd' });
    await expect.poll(() => fullRequests).toBe(1);
    await swMessage(page, { type: 'wm-cache-clear' });
    await expect.poll(() => abortedByClient).toBe(1);
    releaseFill();
    await expectUsageEntries(page, 0);

    expect(await fetchResource(page, url, 'bytes=0-3')).toMatchObject({ cache: 'MISS', body: 'abcd' });
    await expectUsageEntries(page, 1);
    await swMessage(page, { type: 'wm-cache-enabled', enabled: false });
    await swMessage(page, { type: 'wm-cache-clear' });
    releaseFill();
    expect(await fetchResource(page, url, 'bytes=0-3')).toMatchObject({ cache: null, body: 'abcd' });
  } finally {
    releaseFill();
    await new Promise<void>((resolve, reject) => server.close((error) => error ? reject(error) : resolve()));
  }
});
