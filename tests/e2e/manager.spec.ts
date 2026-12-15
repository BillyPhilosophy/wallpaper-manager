import { test, expect } from '@playwright/test';
test.use({ serviceWorkers: 'block' });
const item = { workshopId: '123', title: 'Aurora Landscape', description: 'Fixture scene', type: 'scene', officialPreviewUrl: null, previewContentType: null, metadataJson: { title: 'Aurora Landscape', subscriptions: 12345, favorited: 678 }, localStatus: 'not_downloaded', favorited: false };
test.beforeEach(async ({ page }) => {
  await page.route(/^https:\/\/fonts\.(googleapis|gstatic)\.com\//, (route) => route.abort());
});
test('search, enqueue and download-center journey', async ({ page }) => {
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items: [item], cursor: null, total: 1 } }));
  await page.route('**/api/wallpapers/123/download', (route) => route.fulfill({ json: { job: { id: crypto.randomUUID(), workshopId: '123', status: 'queued', attempt: 1 } } }));
  await page.route('**/api/downloads?**', (route) => route.fulfill({ json: { items: [{ id: '6f67e62b-8a27-4d2b-a77f-e42c67538e45', workshopId: '123', status: 'queued', attempt: 1, errorCode: null, errorMessage: null, createdAt: new Date().toISOString(), startedAt: null, finishedAt: null }], page: 1, pageSize: 50, total: 1 } }));
  await page.goto('/'); await expect(page.getByRole('heading', { name: '发现下一张壁纸' })).toBeVisible(); await expect(page.getByText('Aurora Landscape')).toBeVisible(); await page.getByRole('button', { name: '下载', exact: true }).click();
  await page.getByRole('link', { name: '下载中心' }).click(); await expect(page.getByText('等待 Worker 领取')).toBeVisible(); await expect(page.getByRole('button', { name: '取消' })).toBeVisible();
});
test('QR login is the default Steam sign-in action', async ({ page }) => {
  let started = false;
  const authState = { status: 'auth_required', message: null, accountName: null, steamId: null, updatedAt: new Date().toISOString() };
  await page.route('**/api/steam/auth/status', (route) => route.fulfill({ json: started ? { ...authState, status: 'qr_required' } : authState }));
  await page.route('**/api/steam/auth/qr', (route) => {
    if (route.request().method() === 'POST') started = true;
    return route.fulfill({ json: { status: 'qr_required', qrCode: '██  ██  \n  ████  \n██  ██  \n', updatedAt: new Date().toISOString() } });
  });
  await page.route('**/api/system/capabilities', (route) => route.fulfill({ json: { workerReady: true, steamAuthenticated: false, steamApiKeyConfigured: true, livePreviewTypes: ['scene', 'web'], webwallglVersion: '3.0.2' } }));
  await page.route('**/api/workshop/subscriptions/sync', (route) => route.fulfill({ json: { status: 'idle', total: 0, synced: 0, message: null, updatedAt: new Date().toISOString() } }));
  await page.goto('/settings');
  await page.getByRole('button', { name: '扫码登录', exact: true }).click();
  const qr = page.getByLabel('Steam 登录二维码');
  await expect(qr).toBeVisible();
  expect(await qr.evaluate((element) => (element as HTMLCanvasElement).width)).toBeGreaterThan(0);
  await expect(page.getByText('等待手机扫码')).toBeVisible();
});
test('content filtering defaults on and can be disabled in settings', async ({ page }) => {
  const requests: string[] = [];
  await page.route('**/api/workshop/search**', (route) => { requests.push(route.request().url()); return route.fulfill({ json: { items: [], cursor: null, total: 0 } }); });
  await page.route('**/api/system/capabilities', (route) => route.fulfill({ json: { workerReady: true, steamAuthenticated: false, steamApiKeyConfigured: true, livePreviewTypes: ['scene', 'web'], webwallglVersion: '3.0.2' } }));
  await page.route('**/api/steam/auth/status', (route) => route.fulfill({ json: { status: 'auth_required', message: null, accountName: null, steamId: null, updatedAt: new Date().toISOString() } }));
  await page.goto('/');
  await expect.poll(() => requests.length).toBe(1);
  expect(new URL(requests[0]).searchParams.get('rating')).toBe('everyone,pg13');
  await page.getByRole('link', { name: 'Steam 设置', exact: true }).click();
  const toggle = page.getByRole('switch', { name: '过滤成人和未分级内容' });
  await expect(toggle).toBeChecked();
  await toggle.uncheck();
  await page.getByRole('link', { name: '工坊搜索', exact: true }).click();
  await expect.poll(() => requests.length).toBe(2);
  expect(new URL(requests[1]).searchParams.has('rating')).toBe(false);
  expect(await page.evaluate(() => localStorage.getItem('wallpaper-content-filter'))).toBe('false');
});
test('device confirmation does not require a verification code', async ({ page }) => {
  await page.route('**/api/steam/auth/status', (route) => route.fulfill({ json: { status: 'confirmation_required', message: '请在 Steam 手机 App 中确认本次登录', accountName: 'test', steamId: null, updatedAt: new Date().toISOString() } }));
  await page.route('**/api/steam/auth/qr', (route) => route.fulfill({ json: { status: 'confirmation_required', qrCode: null, updatedAt: null } }));
  await page.route('**/api/system/capabilities', (route) => route.fulfill({ json: { workerReady: true, steamAuthenticated: false, steamApiKeyConfigured: true, livePreviewTypes: ['scene', 'web'], webwallglVersion: '3.0.2' } }));
  await page.route('**/api/workshop/subscriptions/sync', (route) => route.fulfill({ json: { status: 'idle', total: 0, synced: 0, message: null, updatedAt: new Date().toISOString() } }));
  await page.goto('/settings');
  await expect(page.getByText('等待手机确认', { exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: '提交验证码' })).toHaveCount(0);
});
test('known SteamID64 can synchronize subscriptions without Steam login', async ({ page }) => {
  let requestBody = '';
  await page.route('**/api/steam/auth/status', (route) => route.fulfill({ json: { status: 'auth_required', message: null, accountName: null, steamId: null, updatedAt: new Date().toISOString() } }));
  await page.route('**/api/workshop/subscriptions/sync', (route) => {
    const running = route.request().method() === 'POST';
    if (running) requestBody = route.request().postData() || '';
    return route.fulfill({ json: { status: running ? 'running' : 'idle', total: 0, synced: 0, message: null, updatedAt: new Date().toISOString() } });
  });
  await page.route('**/api/wallpapers?**', (route) => route.fulfill({ json: { items: [], page: 1, pageSize: 24, total: 0 } }));
  await page.goto('/subscriptions');
  await page.getByLabel('SteamID64', { exact: true }).fill('76561197960265851');
  await page.getByRole('button', { name: '同步订阅列表', exact: true }).click();
  await expect.poll(() => requestBody).toBe('{"steamId":"76561197960265851"}');
});
test('search filters, page jumps and scroll position are preserved without another request', async ({ page }) => {
  const requests: string[] = [];
  await page.route('**/api/workshop/search**', (route) => {
    requests.push(route.request().url());
    return route.fulfill({ json: { items: [item], cursor: null, total: 200 } });
  });
  await page.route('**/api/wallpapers?**', (route) => route.fulfill({ json: { items: [], page: 1, pageSize: 24, total: 0 } }));
  await page.goto('/');
  await expect.poll(() => requests.length).toBe(1);
  await page.getByLabel('搜索工坊').fill('Aurora');
  await page.getByRole('button', { name: '搜索', exact: true }).click();
  await expect.poll(() => requests.length).toBe(2);
  await page.locator('.filter-menu').filter({ hasText: '类型' }).locator('.menu-trigger').click();
  for (const label of ['网页', '视频', '图片', '应用']) await page.getByLabel(label, { exact: true }).uncheck();
  await page.locator('.filter-menu').filter({ hasText: '内容分级' }).locator('.menu-trigger').click();
  await page.getByLabel('PG13', { exact: true }).uncheck();
  await page.getByLabel('排序方式', { exact: true }).click();
  await page.getByLabel('最多订阅', { exact: true }).click();
  const isFinalFilterRequest = (url: string) => {
    const params = new URL(url).searchParams;
    return params.get('type') === 'scene' && params.get('rating') === 'everyone' && params.get('sort') === 'subscriptions';
  };
  await expect.poll(() => requests.some(isFinalFilterRequest)).toBe(true);
  const finalFilterIndex = requests.findIndex(isFinalFilterRequest);
  await page.evaluate(() => { document.documentElement.style.minHeight = '2000px'; window.scrollTo(0, 500); });
  await page.getByLabel('页码', { exact: true }).fill('2');
  await page.getByRole('button', { name: '跳转', exact: true }).click();
  await expect.poll(() => requests.length).toBe(finalFilterIndex + 2);
  const pageRequest = requests[finalFilterIndex + 1];
  expect(new URL(pageRequest).searchParams.get('page')).toBe('2');
  expect(new URL(pageRequest).searchParams.has('cursor')).toBe(false);
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
  await page.evaluate(() => window.scrollTo(0, 500));
  await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => resolve())));
  await page.getByRole('link', { name: '我的壁纸', exact: true }).click();
  await page.getByRole('link', { name: '工坊搜索', exact: true }).click();
  await expect(page.getByLabel('搜索工坊')).toHaveValue('Aurora');
  await expect(page.getByLabel('页码', { exact: true })).toHaveValue('2');
  await expect(page.getByText('Aurora Landscape')).toBeVisible();
  expect(requests).toHaveLength(finalFilterIndex + 2);
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(500);
});
test('library store restores filters and page independently from search', async ({ page }) => {
  const requests: string[] = [];
  await page.route('**/api/wallpapers?**', (route) => { requests.push(route.request().url()); return route.fulfill({ json: { items: [], page: 1, pageSize: 24, total: 48 } }); });
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items: [], cursor: null, total: 0 } }));
  await page.goto('/library');
  await expect(page.getByText('还没有匹配的壁纸。')).toBeVisible();
  await page.getByLabel('筛选标题或 ID', { exact: true }).fill('Scene');
  await expect.poll(() => requests.some((url) => new URL(url).searchParams.get('q') === 'Scene')).toBe(true);
  await page.getByLabel('页码', { exact: true }).fill('2');
  await page.getByRole('button', { name: '跳转', exact: true }).click();
  await expect.poll(() => requests.some((url) => { const params = new URL(url).searchParams; return params.get('q') === 'Scene' && params.get('page') === '2'; })).toBe(true);
  await page.getByRole('link', { name: '工坊搜索', exact: true }).click();
  await page.getByLabel('搜索工坊').fill('Independent');
  const beforeReturn = requests.length;
  await page.getByRole('link', { name: '我的壁纸', exact: true }).click();
  await expect(page.getByLabel('筛选标题或 ID', { exact: true })).toHaveValue('Scene');
  await expect(page.getByLabel('页码', { exact: true })).toHaveValue('2');
  await expect.poll(() => requests.length).toBeGreaterThan(beforeReturn);
});
test('search and library expose loading states during requests', async ({ page }) => {
  page.on('pageerror', (error) => console.error(`[browser] ${error.message}`));
  let releaseSearch!: () => void;
  const searchGate = new Promise<void>((resolve) => { releaseSearch = resolve; });
  await page.route('**/api/workshop/search**', async (route) => { await searchGate; await route.fulfill({ json: { items: [item], cursor: null, total: 1 } }); });
  await page.goto('/', { waitUntil: 'domcontentloaded' });
  await expect(page.getByRole('heading', { name: '发现下一张壁纸' })).toBeVisible();
  await expect(page.getByRole('status')).toHaveText('正在连接 Steam 创意工坊…');
  releaseSearch();
  await expect(page.getByText('Aurora Landscape')).toBeVisible();
  let releaseLibrary!: () => void;
  const libraryGate = new Promise<void>((resolve) => { releaseLibrary = resolve; });
  await page.route('**/api/wallpapers?**', async (route) => { await libraryGate; await route.fulfill({ json: { items: [], page: 1, pageSize: 24, total: 0 } }); });
  await page.getByRole('link', { name: '我的壁纸', exact: true }).click();
  await expect(page.getByRole('status')).toHaveText('正在读取壁纸库…');
  releaseLibrary();
  await expect(page.getByText('还没有匹配的壁纸。')).toBeVisible();
});
test('download center displays upstream progress and rate', async ({ page }) => {
  const progress = { downloadedBytes: '50000000', totalBytes: '100000000', networkBytes: '25000000', bytesPerSecond: '1000000', percent: 50, updatedAt: new Date().toISOString() };
  await page.route('**/api/downloads?**', (route) => route.fulfill({ json: { items: [{ id: '6f67e62b-8a27-4d2b-a77f-e42c67538e45', workshopId: '123', status: 'downloading', attempt: 1, errorCode: null, errorMessage: null, createdAt: new Date().toISOString(), startedAt: null, finishedAt: null, progress }], page: 1, pageSize: 50, total: 1 } }));
  await page.goto('/downloads');
  await expect(page.getByText('50.0%', { exact: true })).toBeVisible();
  await expect(page.getByText('1.0 MB/s', { exact: true })).toBeVisible();
  await expect(page.getByText('50.0 MB / 100.0 MB', { exact: true })).toBeVisible();
});
test('failed download records can be removed individually and cleared', async ({ page }) => {
  const first = { id: '6f67e62b-8a27-4d2b-a77f-e42c67538e45', workshopId: '123', status: 'failed', attempt: 1, errorCode: 'STEAM_DOWNLOAD_FAILED', errorMessage: '下载失败', createdAt: new Date().toISOString(), startedAt: null, finishedAt: null };
  const second = { ...first, id: 'b80e570f-9df2-4c44-9df2-8316dbac15f5', workshopId: '456' };
  let jobs = [first, second];
  await page.route('**/api/downloads?**', (route) => route.fulfill({ json: { items: jobs, page: 1, pageSize: 50, total: jobs.length } }));
  await page.route(`**/api/downloads/${first.id}`, (route) => { jobs = jobs.filter((job) => job.id !== first.id); return route.fulfill({ json: { deleted: 1 } }); });
  await page.route('**/api/downloads/failed', (route) => { jobs = []; return route.fulfill({ json: { deleted: 1 } }); });
  await page.goto('/downloads');
  await page.getByRole('button', { name: '删除记录', exact: true }).first().click();
  await page.getByRole('button', { name: '仅删除记录', exact: true }).click();
  await expect(page.getByRole('link', { name: '工坊 123' })).toHaveCount(0);
  await expect(page.getByRole('link', { name: '工坊 456' })).toBeVisible();
  page.once('dialog', (dialog) => void dialog.accept());
  await page.getByRole('button', { name: '清空失败记录', exact: true }).click();
  await expect(page.getByText('暂无下载任务。去工坊搜索一张喜欢的壁纸吧。')).toBeVisible();
});
test('completed records can delete local sources after confirmation and preview', async ({ page }) => {
  const completed = { id: '6f67e62b-8a27-4d2b-a77f-e42c67538e45', workshopId: '123', status: 'succeeded', attempt: 1, errorCode: null, errorMessage: null, createdAt: new Date().toISOString(), startedAt: null, finishedAt: null };
  let deleteUrl = '';
  await page.route('**/api/downloads?**', (route) => route.fulfill({ json: { items: [completed], page: 1, pageSize: 20, total: 1 } }));
  await page.route('**/api/downloads/deletion-preview?**', (route) => route.fulfill({ json: { items: [{ workshopId: '123', title: 'Aurora Landscape', officialPreviewUrl: null }] } }));
  await page.route(`**/api/downloads/${completed.id}?deleteSource=true`, (route) => { deleteUrl = route.request().url(); return route.fulfill({ json: { deleted: 0, deleteJobId: crypto.randomUUID() } }); });
  await page.goto('/downloads');
  await page.getByRole('button', { name: '删除记录', exact: true }).click();
  await expect(page.getByRole('dialog', { name: '确认删除？' })).toBeVisible();
  await page.getByRole('checkbox', { name: '同时删除本地源文件及所有关联记录' }).check();
  await expect(page.getByText('Aurora Landscape')).toBeVisible();
  await page.getByRole('button', { name: '删除文件和记录', exact: true }).click();
  await expect.poll(() => deleteUrl).toContain('deleteSource=true');
});
test('downloaded video supports local playback and fullscreen preview', async ({ page }) => {
  const video = { ...item, type: 'video', title: 'Local video', localStatus: 'downloaded' };
  const local = { ...video, status: 'downloaded', subscribed: true, contentRating: 'everyone', localRelativePath: '123', fileSizeBytes: '1024', lastErrorCode: null, lastErrorMessage: null, downloadedAt: new Date().toISOString(), createdAt: new Date().toISOString(), updatedAt: new Date().toISOString() };
  await page.route('**/api/workshop/items/123', (route) => route.fulfill({ json: video }));
  await page.route('**/api/wallpapers/123', (route) => route.fulfill({ json: local }));
  await page.route('**/api/wallpapers/123/preview-descriptor', (route) => route.fulfill({ json: { workshopId: '123', mode: 'local-video', type: 'video', resourceBaseUrl: '/api/wallpapers/123/resources', entry: 'video.mp4', fallbackPreviewUrl: null, degraded: false, message: null } }));
  await page.goto('/wallpaper/123');
  await page.getByRole('button', { name: '启动实时预览', exact: true }).click();
  const player = page.getByLabel('本地视频实时预览');
  await expect(player).toBeVisible();
  await expect(player).toHaveAttribute('src', '/api/wallpapers/123/resources/video.mp4');
  await page.getByRole('button', { name: '全屏预览', exact: true }).click();
  await expect(page.getByRole('button', { name: '退出全屏', exact: true })).toBeVisible();
  await expect(page.getByText('原始画质', { exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: /自动画质/ })).toHaveCount(0);
  expect(await page.evaluate(() => Boolean(document.fullscreenElement || document.querySelector('.preview-immersive')))).toBe(true);
  await page.getByRole('button', { name: '暂停', exact: true }).click();
  await expect(page.getByRole('button', { name: '继续播放', exact: true })).toBeVisible();
  await page.getByRole('button', { name: '继续播放', exact: true }).click();
  await page.getByRole('button', { name: '静音', exact: true }).click();
  await expect.poll(() => player.evaluate((element) => (element as HTMLVideoElement).muted)).toBe(true);
  await page.getByRole('button', { name: '取消静音', exact: true }).click();
  await page.getByRole('button', { name: '铺满', exact: true }).click();
  await expect(player).toHaveCSS('object-fit', 'cover');
  await expect(page.getByRole('button', { name: '预览操作', exact: true })).toBeVisible({ timeout: 12000 });
  await expect(page.locator('.preview-controls')).not.toHaveAttribute('aria-hidden', 'true');
  await page.getByRole('button', { name: '预览操作', exact: true }).click();
  await page.getByRole('button', { name: '退出全屏', exact: true }).click();
  await expect(page.getByRole('button', { name: '全屏预览', exact: true })).toBeVisible();
  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('button', { name: '横屏预览', exact: true }).click();
  await expect(page.locator('.detail-preview')).toHaveClass(/preview-landscape/);
  const landscapeSize = await page.locator('.detail-preview').evaluate((element) => ({ width: parseFloat(getComputedStyle(element).width), height: parseFloat(getComputedStyle(element).height), transform: getComputedStyle(element).transform }));
  expect(landscapeSize.width).toBeGreaterThan(landscapeSize.height);
  expect(landscapeSize.transform).not.toBe('none');
  await page.getByRole('button', { name: '退出全屏', exact: true }).click();
});
test('downloaded unsupported type shows official fallback', async ({ page }) => {
  const local = { ...item, localStatus: 'downloaded', status: 'downloaded', metadataJson: {}, localRelativePath: '123', fileSizeBytes: '1024', lastErrorCode: null, lastErrorMessage: null, downloadedAt: new Date().toISOString(), createdAt: new Date().toISOString(), updatedAt: new Date().toISOString(), type: 'application' };
  await page.route('**/api/workshop/items/123', (route) => route.fulfill({ json: { ...item, type: 'application', localStatus: 'downloaded' } }));
  await page.route('**/api/wallpapers/123/preview-descriptor', (route) => route.fulfill({ json: { workshopId: '123', mode: 'official-preview', type: 'application', fallbackPreviewUrl: null, degraded: true, message: '该类型不支持浏览器实时预览' } }));
  await page.route('**/api/wallpapers/123', (route) => route.fulfill({ json: local }));
  await page.goto('/wallpaper/123'); await page.getByRole('button', { name: '启动实时预览' }).click();
  await expect(page.getByText('该类型不支持浏览器实时预览')).toBeVisible(); await expect(page.getByText('暂无官方预览')).toBeVisible();
});

test('mobile navigation includes favorites and sorting uses a bottom sheet', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items: [item, { ...item, workshopId: '456', title: 'Second Wallpaper' }], cursor: null, total: 2 } }));
  await page.goto('/');
  const tabs = page.locator('.mobile-tab-bar');
  await expect(tabs.getByRole('link', { name: '我的收藏', exact: true })).toBeVisible();
  const first = await page.locator('.wallpaper-card').nth(0).boundingBox();
  const second = await page.locator('.wallpaper-card').nth(1).boundingBox();
  expect(first && second && second.x > first.x && Math.abs(second.y - first.y) < 2).toBe(true);
  await expect(page.locator('.card-stats').first()).toContainText('1.2万');
  await expect(page.locator('.card-stats').first()).toContainText('678');
  await page.getByLabel('排序方式', { exact: true }).click();
  const dialog = page.getByRole('dialog', { name: '排序方式', exact: true });
  await expect(dialog).toBeVisible();
  const box = await dialog.boundingBox();
  expect(box && box.width > 340 && box.y + box.height <= 844).toBe(true);
  await page.getByLabel('最多订阅', { exact: true }).click();
  await expect(page.getByRole('dialog', { name: '排序方式' })).toHaveCount(0);
});

test('appearance settings persist theme and a downloaded dynamic background', async ({ page }) => {
  const pageErrors: string[] = [];
  page.on('pageerror', (error) => pageErrors.push(error.message));
  const local = { ...item, contentRating: 'everyone', subscribed: false, localStatus: 'downloaded', status: 'downloaded', localRelativePath: '123', fileSizeBytes: '1024', lastErrorCode: null, lastErrorMessage: null, downloadedAt: new Date().toISOString(), createdAt: new Date().toISOString(), updatedAt: new Date().toISOString() };
  await page.route('**/api/wallpapers?**', (route) => route.fulfill({ json: { items: [local], page: 1, pageSize: 100, total: 1 } }));
  await page.route('**/api/wallpapers/123/preview-descriptor', (route) => route.fulfill({ json: { workshopId: '123', mode: 'webwallgl', type: 'scene', resourceBaseUrl: '/api/wallpapers/123/resources', entry: 'scene.pkg', fallbackPreviewUrl: null, degraded: false, message: null } }));
  await page.route('**/api/wallpapers/123', (route) => route.fulfill({ json: local }));
  await page.route('**/api/wallpapers/123/resources/project.json', (route) => route.fulfill({ json: { type: 'scene', file: 'scene.pkg' } }));
  await page.route('**/api/wallpapers/123/resources/scene.pkg', async (route) => {
    await new Promise((resolve) => setTimeout(resolve, 10000));
    await route.fulfill({ body: 'pending-scene' });
  });
  await page.route('**/api/groups', (route) => route.fulfill({ json: { items: [{ id: '11111111-1111-4111-8111-111111111111', name: '轮播组', color: '#4f8cff', sortOrder: 0, itemCount: 2, playableCount: 2, updatedAt: new Date().toISOString() }] } }));
  await page.route('**/api/system/capabilities', (route) => route.fulfill({ json: { workerReady: true, steamAuthenticated: false, steamApiKeyConfigured: true, livePreviewTypes: ['scene', 'web'], webwallglVersion: '3.0.2' } }));
  await page.route('**/api/steam/auth/status', (route) => route.fulfill({ json: { status: 'auth_required', message: null, accountName: null, steamId: null, updatedAt: new Date().toISOString() } }));
  await page.route('**/api/steam/auth/qr', (route) => route.fulfill({ json: { status: 'auth_required', qrCode: null, updatedAt: null } }));
  await page.goto('/settings');
  await page.getByRole('button', { name: '浅色', exact: true }).click();
  await page.getByRole('button', { name: 'Aurora Landscape', exact: true }).click();
  const audio = page.getByRole('switch', { name: '播放壁纸音频', exact: true });
  await expect(audio).toBeChecked();
  await audio.uncheck();
  await expect(audio).not.toBeChecked();
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('wallpaper-appearance-v1') || '{}').audioEnabled)).toBe(false);
  const settings = await page.evaluate(() => JSON.parse(localStorage.getItem('wallpaper-appearance-v1') || '{}'));
  expect(settings).toMatchObject({ theme: 'light', backgroundMode: 'dynamic', backgroundId: '123' });
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'light');
  await expect(page.locator('.dynamic-background iframe')).toHaveAttribute('sandbox', 'allow-scripts allow-same-origin');
  await page.getByLabel('轮播分组', { exact: true }).selectOption('11111111-1111-4111-8111-111111111111');
  await page.getByLabel('轮播间隔', { exact: true }).selectOption('15');
  await page.getByRole('button', { name: '随机', exact: true }).click();
  await page.getByRole('button', { name: '视频播完', exact: true }).click();
  await expect.poll(() => page.evaluate(() => JSON.parse(localStorage.getItem('wallpaper-appearance-v1') || '{}').rotationIntervalMinutes)).toBe(15);
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('wallpaper-appearance-v1') || '{}').rotationOrder)).toBe('random');
  expect(await page.evaluate(() => JSON.parse(localStorage.getItem('wallpaper-appearance-v1') || '{}').rotationTrigger)).toBe('videoEnd');
  await page.getByRole('button', { name: '欣赏背景', exact: true }).click();
  await expect(page.locator('.app-shell')).toHaveClass(/is-ui-hidden/);
  await page.getByRole('button', { name: '显示界面', exact: true }).click();
  await expect(page.locator('.app-shell')).not.toHaveClass(/is-ui-hidden/);
  await page.evaluate(() => document.dispatchEvent(new Event('keydown')));
  expect(pageErrors).toEqual([]);
});

test('WebWallGL web wallpapers load resources from the site origin', async ({ page }) => {
  const origins: Array<string | undefined> = [];
  await page.route('**/api/wallpapers/123/resources/project.json', (route) => route.fulfill({ json: { type: 'web', file: 'image/index.html' } }));
  await page.route('**/api/wallpapers/123/resources/image/project.json', (route) => route.fulfill({ json: { type: 'web', file: 'image/index.html' } }));
  await page.route('**/api/wallpapers/123/resources/image/index.html', (route) => route.fulfill({
    contentType: 'text/html',
    body: '<!doctype html><html><body><script>fetch(".config.json").then((response) => { document.body.dataset.resourceStatus = String(response.status); });</script></body></html>',
  }));
  await page.route('**/api/wallpapers/123/resources/image/.config.json', (route) => {
    const origin = route.request().headers().origin;
    origins.push(origin);
    if (origin === 'null') return route.fulfill({ status: 401, body: 'Unauthorized' });
    return route.fulfill({ json: {} });
  });
  await page.goto('/preview.html');
  await page.evaluate(() => window.postMessage({
    type: 'wm-preview-mount',
    descriptor: { workshopId: '123', mode: 'webwallgl', type: 'web', resourceBaseUrl: '/api/wallpapers/123/resources', entry: 'image/index.html', fallbackPreviewUrl: null, degraded: false, message: null },
  }, '*'));
  await expect(page.locator('#preview > iframe')).toHaveAttribute('sandbox', 'allow-scripts allow-same-origin');
  await expect.poll(() => origins.length).toBe(1);
  expect(origins[0]).not.toBe('null');
  await expect.poll(() => page.frames().some((frame) => frame.url().endsWith('/api/wallpapers/123/resources/image/index.html'))).toBe(true);
  const wallpaperFrame = page.frames().find((frame) => frame.url().endsWith('/api/wallpapers/123/resources/image/index.html'));
  expect(await wallpaperFrame?.evaluate(() => window.location.origin)).toBe('http://127.0.0.1:5173');
  await expect(wallpaperFrame?.locator('body')).toHaveAttribute('data-resource-status', '200');
});

test('search restores selected ratings after detail navigation when content filtering is disabled', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('wallpaper-content-filter', 'false'));
  const requests: string[] = [];
  const pg13Item = { ...item, contentRating: 'pg13' };
  await page.route('**/api/workshop/search**', (route) => { requests.push(route.request().url()); return route.fulfill({ json: { items: [pg13Item], cursor: null, total: 1 } }); });
  await page.route('**/api/workshop/items/123', (route) => route.fulfill({ json: pg13Item }));
  await page.route('**/api/wallpapers/123/preview-descriptor', (route) => route.fulfill({ json: { workshopId: '123', mode: 'official-preview', type: 'scene', fallbackPreviewUrl: null, degraded: true, message: null } }));
  await page.route('**/api/wallpapers/123', (route) => route.fulfill({ json: { ...pg13Item, status: 'not_downloaded', createdAt: new Date().toISOString(), updatedAt: new Date().toISOString() } }));
  await page.route('**/api/wallpapers?**', (route) => route.fulfill({ json: { items: [], page: 1, pageSize: 100, total: 0 } }));
  await page.goto('/');
  await page.getByLabel('搜索工坊').fill('Aurora');
  await page.getByRole('button', { name: '搜索', exact: true }).click();
  await page.locator('.filter-menu').filter({ hasText: '内容分级' }).locator('.menu-trigger').click();
  await page.getByLabel('全年龄', { exact: true }).uncheck();
  await page.getByLabel('成人', { exact: true }).uncheck();
  await page.getByRole('button', { name: '完成', exact: true }).click();
  await expect.poll(() => new URL(requests.at(-1)!).searchParams.get('rating')).toBe('pg13');
  await page.locator('.wallpaper-card a').first().click();
  await page.getByRole('link', { name: '← 返回壁纸库' }).click();
  await expect(page.getByLabel('搜索工坊')).toHaveValue('Aurora');
  await expect(page.locator('.wallpaper-card')).toBeVisible();
  await page.locator('.filter-menu').filter({ hasText: '内容分级' }).locator('.menu-trigger').click();
  await expect(page.getByLabel('全年龄', { exact: true })).not.toBeChecked();
  await expect(page.getByLabel('PG13', { exact: true })).toBeChecked();
  await expect(page.getByLabel('成人', { exact: true })).not.toBeChecked();
});

test('enabled content filtering removes mature from restored ratings without resetting other selections', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('wallpaper-content-filter', 'true');
    sessionStorage.setItem('wallpaper-search', JSON.stringify({ ratings: ['pg13', 'mature'] }));
  });
  const requests: string[] = [];
  await page.route('**/api/workshop/search**', (route) => { requests.push(route.request().url()); return route.fulfill({ json: { items: [], cursor: null, total: 0 } }); });
  await page.goto('/');
  await expect.poll(() => requests.length).toBe(1);
  expect(new URL(requests[0]).searchParams.get('rating')).toBe('pg13');
  await page.locator('.filter-menu').filter({ hasText: '内容分级' }).locator('.menu-trigger').click();
  await expect(page.getByLabel('全年龄', { exact: true })).not.toBeChecked();
  await expect(page.getByLabel('PG13', { exact: true })).toBeChecked();
  await expect(page.getByLabel('成人', { exact: true })).toHaveCount(0);
});
