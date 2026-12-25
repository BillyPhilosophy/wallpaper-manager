import { describe, expect, it, vi } from 'vitest';
import { promises as fs } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { wallpaperDirectory } from '@wallpaper-manager/wallpaper-files';
import { WallpapersController } from '../src/wallpapers/wallpapers.controller';
import { extractWebShim, extractWebShimFromPackage, injectWebShim, readWebShim, webwallglVersion } from '../src/wallpapers/web-shim';

describe('Web wallpaper shim', () => {
  it('extracts and cooks the pinned WebWallGL shim bundle', async () => {
    expect(extractWebShim('const shimSource = `window.__we = "line\\n";`;')).toBe('window.__we = "line\n";');
    expect(extractWebShim('const shimSource = `window.__we = "${value}";`;')).toBe('');
    const shim = await readWebShim();
    expect(shim).toContain('wallpaperPropertyListener');
    expect(shim.length).toBeGreaterThan(10000);
    expect(webwallglVersion()).toBe('3.5.0');
  });

  it('locates the shim in hashed chunk files when the entry is a re-export shell', async () => {
    const dir = await fs.mkdtemp(path.join(tmpdir(), 'wm-web-shim-pkg-'));
    try {
      await fs.mkdir(path.join(dir, 'chunks'), { recursive: true });
      await fs.writeFile(path.join(dir, 'package.json'), JSON.stringify({ version: '9.9.9', module: './webwallgl.mjs' }));
      await fs.writeFile(path.join(dir, 'webwallgl.mjs'), 'export { m as mount } from "./chunks/index-abc123.mjs";');
      await fs.writeFile(path.join(dir, 'chunks', 'a-other-xyz.mjs'), 'export const other = 1;');
      await fs.writeFile(path.join(dir, 'chunks', 'index-abc123.mjs'), 'const shimSource = `window.wallpaperPropertyListener = true;`; export const m = 1;');
      const shim = await extractWebShimFromPackage(dir);
      expect(shim).toBe('window.wallpaperPropertyListener = true;');
    } finally {
      await fs.rm(dir, { recursive: true, force: true });
    }
  });

  it('injects the site root and shim before author scripts only once', () => {
    const html = '<html><head><script>window.author = true;</script></head></html>';
    const result = injectWebShim(html, 'window.__we = true;</script><script>window.bad = true;</script>', '/api/wallpapers/123/resources/');
    expect(result).toContain('window.__weSiteRoot="/api/wallpapers/123/resources/"');
    expect(result).toContain('<\\/script><script>window.bad = true;<\\/script>');
    expect(result.indexOf('data-wm-we-shim')).toBeLessThan(result.indexOf('window.author'));
    expect(injectWebShim(result, 'window.__we = true;', '/api/wallpapers/123/resources/')).toBe(result);
  });

  it('serves a real wallpaper HTML entry with the shim', async () => {
    const root = await fs.mkdtemp(path.join(tmpdir(), 'wm-web-shim-'));
    const previousRoot = process.env.STEAM_ROOT;
    try {
      const directory = wallpaperDirectory(root, '123');
      await fs.mkdir(directory, { recursive: true });
      await fs.writeFile(path.join(directory, 'index.html'), '<html><head></head><body>wallpaper</body></html>');
      process.env.STEAM_ROOT = root;
      const response = { setHeader: vi.fn().mockReturnThis(), status: vi.fn().mockReturnThis(), send: vi.fn(), end: vi.fn() };
      const request = { params: { resourcePath: ['index.html'] }, headers: {}, method: 'GET' };
      await new WallpapersController({} as any).resource('123', request as any, response as any);
      expect(response.status).toHaveBeenCalledWith(200);
      expect(response.send.mock.calls[0][0]).toContain('wallpaperPropertyListener');
      expect(response.send.mock.calls[0][0]).toContain('window.__weSiteRoot="/api/wallpapers/123/resources/"');
    } finally {
      if (previousRoot === undefined) delete process.env.STEAM_ROOT; else process.env.STEAM_ROOT = previousRoot;
      await fs.rm(root, { recursive: true, force: true });
    }
  });
});
