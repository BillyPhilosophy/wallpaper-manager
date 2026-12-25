import { expect, test } from '@playwright/test';
import { createServer } from 'node:http';
import { fetchResource, swMessage } from './cache-helpers';

test('video cache streams first, hits clean URLs with ranges, and clears without disabling opt-in', async ({ page }) => {
  let body = 'video-content-v1';
  let fullRequests = 0;
  const server = createServer((request, response) => {
    const url = new URL(request.url || '', 'http://127.0.0.1');
    if (url.pathname !== '/api/wallpapers/123/resources/video.mp4') { response.writeHead(404).end(); return; }
    const bytes = Buffer.from(body);
    if (!request.headers.range) fullRequests += 1;
    const range = /^bytes=(\d+)-(\d*)$/.exec(request.headers.range || '');
    if (range) {
      const start = Number(range[1]);
      const end = range[2] ? Math.min(Number(range[2]), bytes.length - 1) : bytes.length - 1;
      response.writeHead(206, { 'Content-Type': 'video/mp4', 'Content-Length': String(end - start + 1), 'Content-Range': `bytes ${start}-${end}/${bytes.length}`, 'Accept-Ranges': 'bytes', 'Cache-Control': 'no-store' }).end(bytes.subarray(start, end + 1));
      return;
    }
    response.writeHead(200, { 'Content-Type': 'video/mp4', 'Content-Length': String(bytes.length), 'Accept-Ranges': 'bytes', 'Cache-Control': 'no-store' }).end(bytes);
  });
  await new Promise<void>((resolve) => server.listen(3000, '127.0.0.1', resolve));
  try {
    const updatedAt = '2026-01-01T00:00:00.000Z';
    let contentVersion = 'video-hash-v1';
    const wallpaper = { workshopId: '123', title: 'Cached video', description: null, type: 'video', contentRating: 'everyone', subscribed: false, favorited: false, officialPreviewUrl: null, metadataJson: {}, localRelativePath: '123', status: 'downloaded', fileSizeBytes: '1024', lastErrorCode: null, lastErrorMessage: null, downloadedAt: updatedAt, createdAt: updatedAt, updatedAt };
    await page.route('**/api/workshop/items/123', (route) => route.fulfill({ json: { ...wallpaper, localStatus: 'downloaded', previewContentType: null } }));
    await page.route('**/api/wallpapers/123', (route) => route.fulfill({ json: wallpaper }));
    await page.route('**/api/wallpapers/123/preview-descriptor', (route) => route.fulfill({ json: { workshopId: '123', mode: 'local-video', type: 'video', resourceBaseUrl: '/api/wallpapers/123/resources', entry: 'video.mp4', fallbackPreviewUrl: null, degraded: false, message: null, contentVersion } }));

    await page.goto('/settings');
    await page.getByRole('switch', { name: '缓存壁纸资源到本浏览器', exact: true }).check();
    await swMessage(page, { type: 'wm-cache-enabled', enabled: true });
    await swMessage(page, { type: 'wm-cache-prepare', workshopId: '123', version: contentVersion });

    await page.goto('/wallpaper/123');
    await page.getByRole('button', { name: '启动实时预览', exact: true }).click();
    const player = page.getByLabel('本地视频实时预览');
    await expect(player).toBeVisible({ timeout: 15000 });
    await expect(player).toHaveAttribute('src', '/api/wallpapers/123/resources/video.mp4');

    const url = '/api/wallpapers/123/resources/video.mp4';
    expect(await fetchResource(page, url)).toMatchObject({ status: 200, cache: 'MISS', body: 'video-content-v1' });
    await expect.poll(() => swMessage(page, { type: 'wm-cache-usage' }).then((u) => u.entries)).toBe(1);

    const beforeHits = fullRequests;
    expect(await fetchResource(page, url)).toMatchObject({ status: 200, cache: 'HIT', body: 'video-content-v1' });
    expect(await fetchResource(page, url, 'bytes=0-4')).toMatchObject({ status: 206, cache: 'HIT', contentRange: 'bytes 0-4/16', body: 'video' });
    expect(await fetchResource(page, url, 'bytes=13-')).toMatchObject({ status: 206, cache: 'HIT', body: '-v1' });
    expect(fullRequests).toBe(beforeHits);

    await page.goto('/settings');
    await expect(page.getByText('16 B · 1 个文件', { exact: true })).toBeVisible();
    await page.getByRole('button', { name: '清除浏览器缓存', exact: true }).click();
    await expect(page.getByText('0 B · 0 个文件', { exact: true })).toBeVisible();
    await expect(page.getByRole('switch', { name: '缓存壁纸资源到本浏览器', exact: true })).toBeChecked();
    expect(await fetchResource(page, url)).toMatchObject({ cache: 'MISS', body: 'video-content-v1' });
  } finally {
    await new Promise<void>((resolve, reject) => server.close((error) => error ? reject(error) : resolve()));
  }
});
