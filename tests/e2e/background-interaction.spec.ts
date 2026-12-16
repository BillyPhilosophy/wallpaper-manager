import { expect, test } from '@playwright/test';

test.use({ serviceWorkers: 'block' });

test('web background accepts pointer interaction and Escape exits after hiding the UI', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('wallpaper-appearance-v1', JSON.stringify({
    backgroundId: '123',
    backgroundMode: 'dynamic',
    dimming: 45,
    audioEnabled: false,
  })));
  await page.route('**/api/workshop/search**', (route) => route.fulfill({ json: { items: [], cursor: null, total: 0 } }));
  await page.route('**/api/wallpapers/123/preview-descriptor', (route) => route.fulfill({
    json: { workshopId: '123', mode: 'webwallgl', type: 'web', resourceBaseUrl: '/api/wallpapers/123/resources', entry: 'index.html', fallbackPreviewUrl: null, degraded: false, message: null },
  }));
  await page.route('**/api/wallpapers/123/resources/project.json', (route) => route.fulfill({ json: { type: 'web', file: 'index.html' } }));
  await page.route('**/api/wallpapers/123/resources/index.html', (route) => route.fulfill({
    contentType: 'text/html',
    body: '<!doctype html><html><body><button id="hit" style="position:fixed;inset:0;width:100%;height:100%;border:0">wallpaper</button><script>'
      + 'document.getElementById("hit").addEventListener("click", () => { document.body.dataset.clicked = String(Number(document.body.dataset.clicked || "0") + 1); });'
      + 'document.addEventListener("pointermove", () => { document.body.dataset.moved = "yes"; });'
      + '</script></body></html>',
  }));

  await page.goto('/');
  const renderer = page.locator('.dynamic-background .background-renderer');
  await expect(renderer).toBeVisible();
  await expect(renderer).toHaveCSS('pointer-events', 'none');

  await page.getByRole('button', { name: '欣赏背景', exact: true }).click();
  await expect(page.locator('.app-shell')).toHaveClass(/is-ui-hidden/);
  await expect(renderer).toHaveCSS('pointer-events', 'auto');

  await expect.poll(() => page.frames().some((frame) => frame.url().includes('/api/wallpapers/123/resources/index.html'))).toBe(true);
  const frame = page.frames().find((item) => item.url().includes('/api/wallpapers/123/resources/index.html'))!;
  await expect(frame.locator('#hit')).toBeVisible();

  await page.mouse.move(200, 200);
  await expect.poll(() => frame.locator('body').evaluate((body) => body.dataset.moved)).toBe('yes');
  await page.mouse.click(200, 200);
  await expect.poll(() => frame.locator('body').evaluate((body) => body.dataset.clicked)).toBe('1');

  await page.keyboard.press('Escape');
  await expect(page.locator('.app-shell')).not.toHaveClass(/is-ui-hidden/);
  await expect(renderer).toHaveCSS('pointer-events', 'none');
  await expect(page.getByRole('button', { name: '欣赏背景', exact: true })).toBeFocused();
});
