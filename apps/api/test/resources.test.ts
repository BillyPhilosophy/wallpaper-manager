import { describe, expect, it, vi } from 'vitest';
import { promises as fs } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { Writable } from 'node:stream';
import { wallpaperDirectory } from '@wallpaper-manager/wallpaper-files';
import { WallpapersController } from '../src/wallpapers/wallpapers.controller';

function responseRecorder() {
  const headers = new Map<string, string>();
  const chunks: Buffer[] = [];
  let statusCode = 200;
  const response = new Writable({ write(chunk, _encoding, callback) { chunks.push(Buffer.from(chunk)); callback(); } }) as any;
  response.setHeader = (name: string, value: string) => { headers.set(name.toLowerCase(), value); return response; };
  response.status = (value: number) => { statusCode = value; return response; };
  response.send = (body: string) => { response.write(body); response.end(); };
  return {
    response,
    headers,
    body: () => Buffer.concat(chunks).toString(),
    status: () => statusCode,
    finished: () => new Promise<void>((resolve) => response.once('finish', resolve)),
  };
}

describe('wallpaper resource HTTP caching', () => {
  it('supports ETag revalidation, ranges, and If-Range fallback', async () => {
    const root = await fs.mkdtemp(path.join(tmpdir(), 'wm-resource-cache-'));
    const previousRoot = process.env.STEAM_ROOT;
    try {
      const directory = wallpaperDirectory(root, '123');
      await fs.mkdir(directory, { recursive: true });
      await fs.writeFile(path.join(directory, 'video.mp4'), '0123456789');
      process.env.STEAM_ROOT = root;
      const controller = new WallpapersController({} as any);
      const request = (headers: Record<string, string> = {}) => ({ params: { resourcePath: ['video.mp4'] }, headers, method: 'GET' }) as any;

      const first = responseRecorder();
      const finished = first.finished();
      await controller.resource('123', request(), first.response);
      await finished;
      expect(first.status()).toBe(200);
      expect(first.headers.get('cache-control')).toBe('private, max-age=604800');
      expect(first.headers.get('etag')).toBeTruthy();
      expect(first.body()).toBe('0123456789');

      const cached = responseRecorder();
      await controller.resource('123', request({ 'if-none-match': first.headers.get('etag')! }), cached.response);
      expect(cached.status()).toBe(304);
      expect(cached.body()).toBe('');

      const staleRange = responseRecorder();
      const staleFinished = staleRange.finished();
      await controller.resource('123', request({ range: 'bytes=0-3', 'if-range': '"stale"' }), staleRange.response);
      await staleFinished;
      expect(staleRange.status()).toBe(200);
      expect(staleRange.body()).toBe('0123456789');

      const range = responseRecorder();
      const rangeFinished = range.finished();
      await controller.resource('123', request({ range: 'bytes=2-5' }), range.response);
      await rangeFinished;
      expect(range.status()).toBe(206);
      expect(range.headers.get('content-range')).toBe('bytes 2-5/10');
      expect(range.body()).toBe('2345');
    } finally {
      if (previousRoot === undefined) delete process.env.STEAM_ROOT; else process.env.STEAM_ROOT = previousRoot;
      await fs.rm(root, { recursive: true, force: true });
    }
  });
  it('computes a stable content version that changes with files rather than database timestamps', async () => {
    const root = await fs.mkdtemp(path.join(tmpdir(), 'wm-content-version-'));
    const previousRoot = process.env.STEAM_ROOT;
    try {
      const directory = wallpaperDirectory(root, '123');
      await fs.mkdir(directory, { recursive: true });
      await fs.writeFile(path.join(directory, 'video.mp4'), 'first-version');
      await fs.writeFile(path.join(directory, 'index.html'), '<!doctype html><html><head></head><body>hi</body></html>');
      process.env.STEAM_ROOT = root;
      const wallpaper = { workshopId: '123', status: 'downloaded', type: 'video', officialPreviewUrl: null, metadataJson: JSON.stringify({ __entry: 'video.mp4' }), updatedAt: new Date('2026-01-01') };
      const infra = { db: { wallpaper: { findUnique: vi.fn().mockImplementation(async () => ({ ...wallpaper })) } } };
      const controller = new WallpapersController(infra as any);
      const first = await controller.preview('123');
      expect(first.contentVersion).toBeTruthy();
      expect((await controller.preview('123')).contentVersion).toBe(first.contentVersion);

      wallpaper.updatedAt = new Date('2026-02-01');
      expect((await controller.preview('123')).contentVersion).toBe(first.contentVersion);

      await fs.writeFile(path.join(directory, 'video.mp4'), 'second-version-longer');
      expect((await controller.preview('123')).contentVersion).not.toBe(first.contentVersion);

      const html = responseRecorder();
      const finished = html.finished();
      await controller.resource('123', { params: { resourcePath: ['index.html'] }, headers: {}, method: 'GET' } as any, html.response);
      await finished;
      expect(html.headers.get('cache-control')).toBe('no-store');
    } finally {
      if (previousRoot === undefined) delete process.env.STEAM_ROOT; else process.env.STEAM_ROOT = previousRoot;
      await fs.rm(root, { recursive: true, force: true });
    }
  });
  it('lists every regular resource needed for an offline desktop cache', async () => {
    const root = await fs.mkdtemp(path.join(tmpdir(), 'wm-resource-index-'));
    const previousRoot = process.env.STEAM_ROOT;
    try {
      const directory = wallpaperDirectory(root, '123');
      await fs.mkdir(path.join(directory, 'scripts'), { recursive: true });
      await fs.writeFile(path.join(directory, 'project.json'), '{"type":"web"}');
      await fs.writeFile(path.join(directory, 'scripts', 'main.js'), '1234');
      process.env.STEAM_ROOT = root;
      const controller = new WallpapersController({} as any);
      const result = await controller.resourcesIndex('123');
      expect(result).toEqual({ workshopId: '123', files: [
        { path: 'project.json', size: 14 },
        { path: 'scripts/main.js', size: 4 },
      ] });
    } finally {
      if (previousRoot === undefined) delete process.env.STEAM_ROOT; else process.env.STEAM_ROOT = previousRoot;
      await fs.rm(root, { recursive: true, force: true });
    }
  });
});
