import { expect, test, type Page } from '@playwright/test';

test.use({ serviceWorkers: 'block' });

const items = [
  { workshopId: '101', title: 'Amber Valley Night Scene', description: Array.from({ length: 12 }, (_, index) => `第 ${index + 1} 段场景说明：作者描述不会在详情页被硬裁切或内部滚动条截断。`).join('\n'), type: 'scene', contentRating: 'everyone', subscribed: false, favorited: true, officialPreviewUrl: null, previewContentType: null, metadataJson: { subscriptions: 2400, favorited: 120, file_size: 1048576 }, localStatus: 'not_downloaded' },
  { workshopId: '202', title: 'Quiet Mountain Lake', description: 'Short description.', type: 'image', contentRating: 'everyone', subscribed: true, favorited: false, officialPreviewUrl: null, previewContentType: null, metadataJson: { subscriptions: 800 }, localStatus: 'downloaded' },
];

async function mockCommon(page: Page) {
  await page.route(/^https:\/\/fonts\.(googleapis|gstatic)\.com\//, (route) => route.abort());
  await page.route('**/api/groups', (route) => route.fulfill({ json: { items: [{ id: '11111111-1111-4111-8111-111111111111', name: '夜景精选', color: '#E8A33D', sortOrder: 0, itemCount: 12, playableCount: 8, updatedAt: new Date().toISOString() }], system: { all: 32, ungrouped: 20 } } }));
}

test('brand, navigation and conditional pagination follow the shared contract', async ({ page }) => {
  await mockCommon(page);
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items, cursor: null, total: 2 } }));
  await page.goto('/');
  await expect(page.locator('.sidebar .brand .brand-word strong')).toHaveText('Wallpaper');
  await expect(page.locator('.sidebar .brand .brand-word em')).toHaveText('Atelier');
  await expect(page.getByRole('link', { name: '设置', exact: true })).toBeVisible();
  await expect(page.locator('.eyebrow')).toHaveCount(0);
  await expect(page.locator('.pagination')).toHaveCount(0);
  await expect(page.locator('body')).not.toContainText('DSH');
  await expect(page.locator('.sidebar .brand .pixel-tv')).toBeVisible();
  await expect(page.locator('.wp-no').first()).toHaveText('NO. 101');
  expect(await page.evaluate(() => document.fonts.load('600 16px "Barlow Condensed"', 'NO. 101').then((fonts) => fonts.length))).toBeGreaterThan(0);
  await expect(page.locator('.toolbar-panel.cut-panel')).toHaveCSS('border-radius', '0px');
});

test('detail supports expand/collapse, background tooltip and keyboard sequence navigation', async ({ page }) => {
  await mockCommon(page);
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items, cursor: null, total: 2 } }));
  await page.route('**/api/workshop/items/**', (route) => {
    const id = new URL(route.request().url()).pathname.split('/').pop();
    return route.fulfill({ json: items.find((entry) => entry.workshopId === id) || items[0] });
  });
  await page.route('**/api/wallpapers/**', (route) => {
    const id = new URL(route.request().url()).pathname.split('/')[3];
    const base = items.find((entry) => entry.workshopId === id) || items[0];
    return route.fulfill({ json: { ...base, status: base.localStatus, updatedAt: new Date().toISOString() } });
  });
  await page.route('**/api/wallpapers/*/preview-descriptor', (route) => route.fulfill({ json: { workshopId: '101', mode: 'official-preview', type: 'scene', fallbackPreviewUrl: null, degraded: true, message: null } }));

  await page.goto('/');
  await page.locator('.wp-thumb-link').first().click();
  await expect(page).toHaveURL(/\/wallpaper\/101$/);
  await expect(page.getByRole('link', { name: '← 返回工坊搜索' })).toBeVisible();
  const description = page.locator('.description');
  await expect(description).toHaveClass(/description$/);
  await page.getByRole('button', { name: '展开全文', exact: true }).click();
  await expect(description).toHaveClass(/is-expanded/);
  await page.getByRole('button', { name: '收起', exact: true }).click();

  await page.keyboard.press('ArrowRight');
  await expect(page).toHaveURL(/\/wallpaper\/202$/);
  await expect(page.getByRole('button', { name: '设为网页背景', exact: true })).toBeVisible();
  await expect(page.getByRole('button', { name: '设为网页背景', exact: true })).toHaveAttribute('title', /不会修改电脑桌面/);
  await page.keyboard.press('ArrowLeft');
  await expect(page).toHaveURL(/\/wallpaper\/101$/);
});

test.describe('touch layout', () => {
test.use({ hasTouch: true, isMobile: true });
test('touch cards expose actions, group chips work and floating batch bar stays above mobile tabs', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await mockCommon(page);
  const downloaded = { ...items[0], localStatus: 'downloaded' };
  await page.route('**/api/wallpapers?**', (route) => route.fulfill({ json: { items: [downloaded], page: 1, pageSize: 24, total: 1 } }));
  await page.goto('/library');
  const chip = page.locator('.group-chip').filter({ hasText: '夜景精选' });
  await expect(chip).toBeVisible();
  await chip.click();
  await expect(page).toHaveURL(/group=/);

  await page.getByRole('button', { name: '批量分组', exact: true }).click();
  const checkbox = page.getByLabel('选择 Amber Valley Night Scene', { exact: true });
  await checkbox.check();
  await expect(page.locator('.wp-card')).toHaveClass(/is-selected/);
  const selectedColors = await page.locator('.wp-card').evaluate((el) => {
    const probe = document.createElement('span');
    probe.style.color = 'var(--accent-text)';
    document.body.append(probe);
    const expected = getComputedStyle(probe).color;
    probe.remove();
    return { title: getComputedStyle(el.querySelector('.wp-title')!).color, expected };
  });
  expect(selectedColors.title).toBe(selectedColors.expected);
  await expect.poll(() => page.locator('.wp-thumb').first().evaluate((el) => getComputedStyle(el, '::after').opacity)).toBe('1');
  const barBox = await page.locator('.bulk-group-bar').boundingBox();
  const tabBox = await page.locator('.mobile-tab-bar').boundingBox();
  expect(barBox && tabBox && barBox.y + barBox.height <= tabBox.y).toBe(true);
  await page.getByRole('button', { name: '退出批量模式', exact: true }).click();

  await page.goto('/');
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items: [items[0]], cursor: null, total: 1 } }));
  await page.reload();
  const download = page.getByRole('button', { name: '下载', exact: true });
  await expect(download).toHaveCSS('opacity', '1');
  const buttonBox = await download.boundingBox();
  const thumbBox = await page.locator('.wp-thumb').first().boundingBox();
  expect(buttonBox && thumbBox && buttonBox.x + buttonBox.width <= thumbBox.x + thumbBox.width && buttonBox.y + buttonBox.height <= thumbBox.y + thumbBox.height).toBe(true);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});
});

test('settings preview and group color palette work on desktop and mobile', async ({ page }) => {
  await mockCommon(page);
  let posted = '';
  await page.route('**/api/groups', (route) => {
    if (route.request().method() === 'POST') posted = route.request().postData() || '';
    return route.fulfill({ json: { items: [], system: { all: 0, ungrouped: 0 } } });
  });
  await page.route('**/api/wallpapers?**', (route) => route.fulfill({ json: { items: [], page: 1, pageSize: 100, total: 0 } }));
  await page.route('**/api/system/capabilities', (route) => route.fulfill({ json: { workerReady: true, steamAuthenticated: false, steamApiKeyConfigured: true, livePreviewTypes: ['scene', 'web'], webwallglVersion: '3.0.2' } }));
  await page.route('**/api/steam/auth/**', (route) => route.fulfill({ json: { status: 'auth_required', message: null, accountName: null, steamId: null, updatedAt: new Date().toISOString(), qrCode: null } }));
  await page.goto('/settings');
  await expect(page.getByLabel('外观预览', { exact: true })).toBeVisible();
  await page.goto('/groups');
  await page.getByLabel('选择颜色 #52B788', { exact: true }).click();
  await page.getByPlaceholder('例如：夜景、动漫、常用').fill('森林绿');
  await page.getByRole('button', { name: '创建分组', exact: true }).click();
  await expect.poll(() => posted).toContain('#52B788');
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(page.getByLabel('色板选择器')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
});


test('cut skeleton keeps the exact loading status text without extra status regions', async ({ page }) => {
  await mockCommon(page);
  let release!: () => void;
  const gate = new Promise<void>((resolve) => { release = resolve; });
  await page.route('**/api/workshop/search**', async (route) => { await gate; await route.fulfill({ json: { items, cursor: null, total: 2 } }); });
  await page.goto('/', { waitUntil: 'domcontentloaded' });
  await expect(page.getByRole('status')).toHaveText('正在连接 Steam 创意工坊…');
  await expect(page.locator('.skeleton-thumb').first()).toBeVisible();
  release();
  await expect(page.getByText('Amber Valley Night Scene')).toBeVisible();
});
