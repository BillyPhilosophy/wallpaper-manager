import { expect, type Page } from '@playwright/test';

export async function swMessage<T = any>(page: Page, data: Record<string, unknown>): Promise<T> {
  return page.evaluate((payload) => new Promise<T>((resolve, reject) => {
    const controller = navigator.serviceWorker.controller;
    if (!controller) { reject(new Error('页面尚未被 Service Worker 控制')); return; }
    const channel = new MessageChannel();
    const timer = setTimeout(() => reject(new Error('Service Worker 响应超时')), 15000);
    channel.port1.onmessage = (event) => {
      clearTimeout(timer);
      channel.port1.close();
      if (event.data?.error) reject(new Error(event.data.error));
      else resolve(event.data as T);
    };
    controller.postMessage(payload, [channel.port2]);
  }), data);
}

export async function fetchResource(page: Page, url: string, range?: string) {
  return page.evaluate(async ({ url, range }) => {
    const response = await fetch(url, range ? { headers: { Range: range } } : undefined);
    return {
      status: response.status,
      cache: response.headers.get('x-wallpaper-cache'),
      contentRange: response.headers.get('content-range'),
      contentType: response.headers.get('content-type'),
      body: await response.text(),
    };
  }, { url, range });
}

export async function enableCache(page: Page) {
  await page.goto('/settings');
  await page.getByRole('switch', { name: '缓存壁纸资源到本浏览器', exact: true }).check();
  await swMessage(page, { type: 'wm-cache-enabled', enabled: true });
}

export async function cacheEntries(page: Page): Promise<number> {
  const usage = await swMessage<{ bytes: number; entries: number }>(page, { type: 'wm-cache-usage' });
  return usage.entries;
}

export async function expectUsageEntries(page: Page, expected: number) {
  await expect.poll(() => cacheEntries(page)).toBe(expected);
}
