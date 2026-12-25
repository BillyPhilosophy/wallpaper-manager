// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, waitFor } from '@testing-library/react';
import type { PreviewDescriptor } from '@wallpaper-manager/contracts';
import { LivePreview } from '../src/features/live-preview/LivePreview';
import { BrowserCacheProvider } from '../src/features/browser-cache/BrowserCacheContext';
import { cancelBrowserCache, prepareBrowserCache } from '../src/features/browser-cache/client';

vi.mock('../src/features/browser-cache/client', () => ({
  prepareBrowserCache: vi.fn().mockResolvedValue(undefined),
  cancelBrowserCache: vi.fn().mockResolvedValue(undefined),
  setBrowserCacheEnabled: vi.fn().mockResolvedValue(undefined),
  browserCacheUsage: vi.fn().mockResolvedValue({ bytes: 0, entries: 0 }),
  clearBrowserCache: vi.fn().mockResolvedValue(undefined),
}));

const descriptor: PreviewDescriptor = { workshopId: '1', mode: 'local-video', type: 'video', entry: 'video.mp4', resourceBaseUrl: '/api/wallpapers/1/resources', fallbackPreviewUrl: null, degraded: false, message: null };

function mockCacheSupport() {
  Object.defineProperty(window, 'caches', { configurable: true, value: {} });
  Object.defineProperty(window, 'indexedDB', { configurable: true, value: {} });
  Object.defineProperty(navigator, 'serviceWorker', { configurable: true, value: {} });
}

describe('browser resource cache scope', () => {
  afterEach(() => { cleanup(); localStorage.clear(); vi.clearAllMocks(); });

  it('marks foreground video previews without blocking render on cache preparation', async () => {
    mockCacheSupport();
    localStorage.setItem('wallpaper-video-cache-enabled', 'true');
    vi.mocked(prepareBrowserCache).mockReturnValue(new Promise(() => undefined));
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const view = render(<BrowserCacheProvider><LivePreview descriptor={descriptor} cacheVersion="hash-v1"/></BrowserCacheProvider>);
    expect(view.getByLabelText('本地视频实时预览').getAttribute('src')).toBe('/api/wallpapers/1/resources/video.mp4');
    expect(view.queryByText('正在准备浏览器缓存…')).toBeNull();
    await waitFor(() => expect(prepareBrowserCache).toHaveBeenCalledWith('1', 'hash-v1'));
    view.unmount();
    await waitFor(() => expect(cancelBrowserCache).toHaveBeenCalledWith('1', 'hash-v1'));
  });

  it('prepares cache for dynamic backgrounds too and keeps clean resource URLs', async () => {
    mockCacheSupport();
    localStorage.setItem('wallpaper-video-cache-enabled', 'true');
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const view = render(<BrowserCacheProvider><LivePreview descriptor={descriptor} background cacheVersion="hash-v1"/></BrowserCacheProvider>);
    expect(view.container.querySelector('video')?.getAttribute('src')).toBe('/api/wallpapers/1/resources/video.mp4');
    await waitFor(() => expect(prepareBrowserCache).toHaveBeenCalledWith('1', 'hash-v1'));
  });

  it('prepares cache for Scene and Web previews when versioned', async () => {
    mockCacheSupport();
    localStorage.setItem('wallpaper-video-cache-enabled', 'true');
    const scene: PreviewDescriptor = { ...descriptor, mode: 'webwallgl', type: 'scene', entry: 'scene.pkg' };
    const view = render(<BrowserCacheProvider><LivePreview descriptor={scene} cacheVersion="scene-hash-v1"/></BrowserCacheProvider>);
    expect(view.getByLabelText('WebWallGL 实时预览')).toBeTruthy();
    await waitFor(() => expect(prepareBrowserCache).toHaveBeenCalledWith('1', 'scene-hash-v1'));
  });

  it('does not prepare cache when version is missing or cache is disabled', async () => {
    mockCacheSupport();
    localStorage.setItem('wallpaper-video-cache-enabled', 'false');
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const disabled = render(<BrowserCacheProvider><LivePreview descriptor={descriptor} cacheVersion="hash-v1"/></BrowserCacheProvider>);
    expect(prepareBrowserCache).not.toHaveBeenCalled();
    disabled.unmount();

    localStorage.setItem('wallpaper-video-cache-enabled', 'true');
    render(<BrowserCacheProvider><LivePreview descriptor={descriptor} cacheVersion=""/></BrowserCacheProvider>);
    expect(prepareBrowserCache).not.toHaveBeenCalled();
  });
});
