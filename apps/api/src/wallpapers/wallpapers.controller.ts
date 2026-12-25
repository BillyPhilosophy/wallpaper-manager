import { BadRequestException, Body, ConflictException, Controller, Delete, Get, Header, HttpCode, NotFoundException, Param, Post, Query, Req, Res, ServiceUnavailableException } from '@nestjs/common';
import { randomUUID } from 'node:crypto';
import { createReadStream, promises as fs } from 'node:fs';
import path from 'node:path';
import type { Request, Response } from 'express';
import { ACTIVE_DOWNLOAD_STATUSES, CONTENT_RATINGS, WALLPAPER_STATUSES, WALLPAPER_TYPES, type DownloadProgress } from '@wallpaper-manager/contracts';
import { assertWorkshopId, listWallpaperResources, previewDescriptor, resolveResourcePath, safeJobId, wallpaperContentVersion, wallpaperDirectory } from '@wallpaper-manager/wallpaper-files';
import { filterValues, Infrastructure, serializeJob, serializeWallpaper } from '../common';
import { injectWebShim, readWebShim, webwallglVersion } from './web-shim';

const mime: Record<string, string> = { '.html': 'text/html; charset=utf-8', '.htm': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.json': 'application/json; charset=utf-8', '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.gif': 'image/gif', '.webp': 'image/webp', '.svg': 'image/svg+xml', '.mp4': 'video/mp4', '.webm': 'video/webm', '.mp3': 'audio/mpeg', '.ogg': 'audio/ogg', '.wav': 'audio/wav', '.pkg': 'application/octet-stream', '.tex': 'application/octet-stream', '.wasm': 'application/wasm' };

function etagMatches(header: string | undefined, etag: string): boolean {
  if (!header) return false;
  return header.trim() === '*' || header.split(',').some((value) => value.trim() === etag);
}

async function workerDownloadProgress(): Promise<Map<string, DownloadProgress>> {
  try {
    const response = await fetch('http://worker:9780/downloads/progress', { signal: AbortSignal.timeout(3000) });
    if (!response.ok) return new Map();
    const items = await response.json() as (DownloadProgress & { jobId: string })[];
    return new Map(items.map((item) => [item.jobId, { downloadedBytes: item.downloadedBytes, totalBytes: item.totalBytes, networkBytes: item.networkBytes, bytesPerSecond: item.bytesPerSecond, percent: item.percent, updatedAt: item.updatedAt }]));
  } catch {
    return new Map();
  }
}

@Controller()
export class WallpapersController {
  constructor(private readonly infra: Infrastructure) {}
  @Get('wallpapers')
  async list(@Query('q') q = '', @Query('type') type = '', @Query('rating') rating = '', @Query('status') status = '', @Query('subscribed') subscribed = '', @Query('page') pageValue = '1', @Query('pageSize') sizeValue = '24', @Query('groupId') groupId = '') {
    const page = positive(pageValue, 1); const pageSize = Math.min(positive(sizeValue, 24), 100);
    const types = filterValues(type, WALLPAPER_TYPES, '无效类型'); const ratings = filterValues(rating, CONTENT_RATINGS, '无效内容分级');
    if (status && !WALLPAPER_STATUSES.includes(status as any)) throw new BadRequestException('无效状态');
    if (subscribed && !['true', 'false'].includes(subscribed)) throw new BadRequestException('无效订阅状态');
    if (groupId && groupId !== 'none') safeJobId(groupId);
    const groupWhere = groupId === 'none' ? { none: {} } : groupId ? { some: { groupId } } : undefined;
    const where = { ...(q ? { OR: [{ title: { contains: q.slice(0, 100) } }, { workshopId: { contains: q.slice(0, 100) } }] } : {}), ...(type ? { type: { in: types } } : {}), ...(rating ? { contentRating: { in: ratings } } : {}), ...(status ? { status } : {}), ...(subscribed ? { subscribed: subscribed === 'true' } : {}), ...(groupWhere ? { groupItems: groupWhere } : {}) };
    const [items, total] = await Promise.all([this.infra.db.wallpaper.findMany({ where, orderBy: { updatedAt: 'desc' }, skip: (page - 1) * pageSize, take: pageSize }), this.infra.db.wallpaper.count({ where })]);
    const favs = items.length ? await this.infra.db.favorite.findMany({ where: { workshopId: { in: items.map((i) => i.workshopId) } }, select: { workshopId: true } }) : [];
    const favSet = new Set(favs.map((f) => f.workshopId));
    const links = items.length && this.infra.db.wallpaperGroupItem ? await this.infra.db.wallpaperGroupItem.findMany({ where: { workshopId: { in: items.map((i) => i.workshopId) } }, select: { workshopId: true, groupId: true } }) : [];
    return { items: items.map((i) => ({ ...serializeWallpaper(i), favorited: favSet.has(i.workshopId), groupIds: links.filter((link) => link.workshopId === i.workshopId).map((link) => link.groupId) })), page, pageSize, total };
  }
  @Get('wallpapers/:workshopId')
  async get(@Param('workshopId') id: string) { const wallpaper = await this.find(id); const favorited = !!(await this.infra.db.favorite.findUnique({ where: { workshopId: id } })); return { ...serializeWallpaper(wallpaper), favorited }; }
  @Post('wallpapers/:workshopId/download')
  async download(@Param('workshopId') id: string) {
    assertWorkshopId(id);
    const queued = await this.infra.downloads.count();
    if (queued >= Number(process.env.MAX_QUEUE_LENGTH || 20)) throw new ServiceUnavailableException({ code: 'CONFLICT', message: '下载队列已满' });
    const job = await this.infra.db.$transaction(async (tx) => {
      const wallpaper = await tx.wallpaper.upsert({ where: { workshopId: id }, update: {}, create: { workshopId: id, title: `工坊壁纸 ${id}` } });
      const active = await tx.downloadJob.findFirst({ where: { workshopId: id, status: { in: [...ACTIVE_DOWNLOAD_STATUSES] } } });
      if (active) return active;
      if (wallpaper.status === 'downloaded' || wallpaper.status === 'deleting') return null;
      const created = await tx.downloadJob.create({ data: { id: randomUUID(), workshopId: id, activeWorkshopId: id } });
      await tx.wallpaper.update({ where: { workshopId: id }, data: { status: 'queued', lastErrorCode: null, lastErrorMessage: null } });
      return created;
    });
    if (!job) return { job: null, wallpaper: serializeWallpaper(await this.find(id)) };
    if (job.status === 'queued') await this.enqueueDownload(job);
    return { job: serializeJob(job) };
  }
  @Get('downloads')
  async jobs(@Query('status') status = '', @Query('page') value = '1', @Query('pageSize') sizeValue = '20') {
    const page = positive(value, 1); const pageSize = Math.min(positive(sizeValue, 20), 100); const where = status ? { status } : {};
    const [items, total] = await Promise.all([this.infra.db.downloadJob.findMany({ where, orderBy: { createdAt: 'desc' }, skip: (page - 1) * pageSize, take: pageSize }), this.infra.db.downloadJob.count({ where })]);
    const progress = items.some((item) => ACTIVE_DOWNLOAD_STATUSES.includes(item.status as any)) ? await workerDownloadProgress() : new Map<string, DownloadProgress>();
    return { items: items.map((job) => ({ ...serializeJob(job), ...(progress.has(job.id) ? { progress: progress.get(job.id) } : {}) })), page, pageSize, total };
  }
  @Get('downloads/deletion-preview')
  async deletionPreview(@Query('jobId') jobId?: string) {
    let ids: string[];
    if (jobId) {
      safeJobId(jobId);
      const job = await this.infra.db.downloadJob.findUnique({ where: { id: jobId } });
      if (!job) throw new NotFoundException('任务不存在');
      ids = [job.workshopId];
    } else {
      const jobs = await this.infra.db.downloadJob.findMany({ where: { status: 'succeeded' }, select: { workshopId: true } });
      ids = [...new Set(jobs.map((job: { workshopId: string }) => job.workshopId))];
    }
    const items = ids.length ? await this.infra.db.wallpaper.findMany({ where: { workshopId: { in: ids }, status: 'downloaded' }, select: { workshopId: true, title: true, officialPreviewUrl: true } }) : [];
    return { items };
  }
  @Get('downloads/:jobId')
  async job(@Param('jobId') id: string) { safeJobId(id); const job = await this.infra.db.downloadJob.findUnique({ where: { id } }); if (!job) throw new NotFoundException('任务不存在'); return serializeJob(job); }
  @Delete('downloads/failed')
  async clearFailedJobs() { const result = await this.infra.db.downloadJob.deleteMany({ where: { status: 'failed' } }); return { deleted: result.count }; }
  @Post('downloads/clear-completed')
  async clearCompleted(@Body() body?: { deleteSource?: unknown }) {
    if (body?.deleteSource !== true) { const result = await this.infra.db.downloadJob.deleteMany({ where: { status: 'succeeded' } }); return { deleted: result.count, queued: 0, failed: 0 }; }
    const jobs = await this.infra.db.downloadJob.findMany({ where: { status: 'succeeded' }, select: { workshopId: true } });
    const ids = [...new Set(jobs.map((job: { workshopId: string }) => job.workshopId))];
    const wallpapers = ids.length ? await this.infra.db.wallpaper.findMany({ where: { workshopId: { in: ids }, status: 'downloaded' }, select: { workshopId: true } }) : [];
    const sourceIds = wallpapers.map((wallpaper: { workshopId: string }) => wallpaper.workshopId);
    const removed = await this.infra.db.downloadJob.deleteMany({ where: { status: 'succeeded', workshopId: { notIn: sourceIds } } });
    const failed: string[] = [];
    for (const workshopId of sourceIds) {
      try { await this.queueSourceDeletion(workshopId); } catch { failed.push(workshopId); }
    }
    return { deleted: removed.count, queued: sourceIds.length - failed.length, failed: failed.length };
  }
  @Delete('downloads/:jobId')
  async removeJob(@Param('jobId') id: string, @Query('deleteSource') deleteSource = '') {
    safeJobId(id);
    if (deleteSource && deleteSource !== 'true') throw new BadRequestException('无效删除选项');
    const job = await this.infra.db.downloadJob.findUnique({ where: { id } });
    if (!job) throw new NotFoundException('任务不存在');
    if (!['failed', 'cancelled', 'succeeded'].includes(job.status)) throw new ConflictException('仅已结束任务可删除');
    if (deleteSource === 'true') {
      const wallpaper = await this.infra.db.wallpaper.findUnique({ where: { workshopId: job.workshopId } });
      if (wallpaper?.status === 'downloaded') {
        const deleteJobId = await this.queueSourceDeletion(job.workshopId);
        return { deleted: 0, deleteJobId };
      }
    }
    const result = await this.infra.db.downloadJob.deleteMany({ where: { id, status: { in: ['failed', 'cancelled', 'succeeded'] } } });
    return { deleted: result.count };
  }
  @Post('downloads/:jobId/cancel') @HttpCode(200)
  async cancel(@Param('jobId') id: string) {
    safeJobId(id); const job = await this.infra.db.downloadJob.findUnique({ where: { id } }); if (!job) throw new NotFoundException('任务不存在');
    if (!ACTIVE_DOWNLOAD_STATUSES.includes(job.status as any)) return serializeJob(job);
    await this.infra.redis.set(`wallpaper:cancel:${id}`, '1', 'EX', 3600);
    const changed = await this.infra.db.downloadJob.updateMany({ where: { id, status: { in: [...ACTIVE_DOWNLOAD_STATUSES] } }, data: { status: 'cancelled', activeWorkshopId: null, errorCode: 'CANCELLED', errorMessage: '用户已取消', finishedAt: new Date() } });
    if (changed.count) await this.infra.db.wallpaper.updateMany({ where: { workshopId: job.workshopId, status: { in: ['queued', 'downloading', 'verifying', 'publishing'] } }, data: { status: 'not_downloaded' } });
    const queued = await this.infra.downloads.getJob(id); if (queued) await queued.remove().catch(() => undefined);
    return serializeJob(await this.infra.db.downloadJob.findUnique({ where: { id } }));
  }
  @Post('downloads/:jobId/retry')
  async retry(@Param('jobId') id: string) {
    safeJobId(id); const old = await this.infra.db.downloadJob.findUnique({ where: { id } }); if (!old) throw new NotFoundException('任务不存在');
    if (!['failed', 'cancelled'].includes(old.status)) throw new ConflictException('仅失败或已取消任务可重试');
    const job = await this.infra.db.$transaction(async (tx) => {
      const active = await tx.downloadJob.findFirst({ where: { workshopId: old.workshopId, status: { in: [...ACTIVE_DOWNLOAD_STATUSES] } } });
      if (active) return active;
      const created = await tx.downloadJob.create({ data: { id: randomUUID(), workshopId: old.workshopId, activeWorkshopId: old.workshopId, attempt: old.attempt + 1 } });
      await tx.wallpaper.update({ where: { workshopId: old.workshopId }, data: { status: 'queued', lastErrorCode: null, lastErrorMessage: null } });
      return created;
    });
    if (job.status === 'queued') await this.enqueueDownload(job);
    return { job: serializeJob(job) };
  }
  @Delete('wallpapers/:workshopId')
  async remove(@Param('workshopId') id: string) {
    assertWorkshopId(id); const wallpaper = await this.find(id);
    if (wallpaper.status !== 'downloaded') throw new ConflictException('仅已下载壁纸可删除');
    return { deleteJobId: await this.queueSourceDeletion(id) };
  }
  @Get('wallpapers/:workshopId/preview-descriptor')
  async preview(@Param('workshopId') id: string) {
    const wallpaper = await this.find(id); let entry: string | null = null; let contentVersion: string | null = null;
    const steamRoot = process.env.STEAM_ROOT || './steam-data';
    if (wallpaper.status === 'downloaded') {
      const project = JSON.parse(wallpaper.metadataJson || '{}'); entry = typeof project.__entry === 'string' ? project.__entry : null;
      if (!entry) { try { const { inspectWallpaper } = await import('@wallpaper-manager/wallpaper-files'); entry = (await inspectWallpaper(wallpaperDirectory(steamRoot, id))).entry; } catch { entry = null; } }
      try { contentVersion = `${await wallpaperContentVersion(steamRoot, id)}-${webwallglVersion()}`; } catch { contentVersion = null; }
    }
    return { ...previewDescriptor(id, wallpaper.type as any, entry, wallpaper.officialPreviewUrl, wallpaper.status === 'downloaded'), contentVersion };
  }
  @Get('wallpapers/:workshopId/resources-index')
  async resourcesIndex(@Param('workshopId') id: string) {
    assertWorkshopId(id);
    return { workshopId: id, files: await listWallpaperResources(process.env.STEAM_ROOT || './steam-data', id) };
  }
  @Get('wallpapers/:workshopId/resources/{*resourcePath}')
  @Header('Access-Control-Allow-Origin', '*')
  @Header('X-Content-Type-Options', 'nosniff')
  async resource(@Param('workshopId') id: string, @Req() request: Request, @Res() response: Response) {
    const raw = request.params.resourcePath; const relative = Array.isArray(raw) ? raw.join('/') : raw;
    const file = await resolveResourcePath(process.env.STEAM_ROOT || './steam-data', id, relative);
    const stat = await fs.stat(file); const type = mime[path.extname(file).toLowerCase()] || 'application/octet-stream';
    response.setHeader('Content-Type', type); response.setHeader('Accept-Ranges', 'bytes'); response.setHeader('Cache-Control', 'private, max-age=604800');
    const etag = `"${stat.size.toString(16)}-${Math.floor(stat.mtimeMs * 1000).toString(16)}"`;
    response.setHeader('ETag', etag); response.setHeader('Last-Modified', new Date(stat.mtimeMs).toUTCString());
    if (type.startsWith('text/html')) {
      const html = injectWebShim(await fs.readFile(file, 'utf8'), await readWebShim(), `/api/wallpapers/${id}/resources/`);
      response.status(200).setHeader('Cache-Control', 'no-store').setHeader('Content-Length', Buffer.byteLength(html));
      if (request.method === 'HEAD') response.end(); else response.send(html);
      return;
    }
    if (etagMatches(request.headers['if-none-match'], etag)) { response.status(304).end(); return; }
    const range = request.headers['if-range'] && request.headers['if-range'] !== etag ? undefined : request.headers.range; let start = 0; let end = stat.size - 1; let status = 200;
    if (range) {
      const match = /^bytes=(\d*)-(\d*)$/.exec(range); if (!match) { response.status(416).setHeader('Content-Range', `bytes */${stat.size}`).end(); return; }
      if (!match[1] && match[2]) start = Math.max(0, stat.size - Number(match[2])); else start = Number(match[1]);
      if (match[2] && match[1]) end = Math.min(Number(match[2]), end);
      if (!Number.isSafeInteger(start) || start > end || start >= stat.size) { response.status(416).setHeader('Content-Range', `bytes */${stat.size}`).end(); return; }
      status = 206; response.setHeader('Content-Range', `bytes ${start}-${end}/${stat.size}`);
    }
    response.status(status).setHeader('Content-Length', end - start + 1);
    if (request.method === 'HEAD') { response.end(); return; }
    const stream = createReadStream(file, { start, end }); stream.on('error', () => response.destroy()); stream.pipe(response);
  }
  private async queueSourceDeletion(workshopId: string): Promise<string> {
    const active = await this.infra.db.downloadJob.findFirst({ where: { workshopId, status: { in: [...ACTIVE_DOWNLOAD_STATUSES] } } });
    if (active) throw new ConflictException('存在活跃任务');
    const changed = await this.infra.db.wallpaper.updateMany({ where: { workshopId, status: 'downloaded' }, data: { status: 'deleting' } });
    if (!changed.count) throw new ConflictException('壁纸状态已变化');
    const deleteJobId = randomUUID();
    try {
      await this.infra.deletions.add('delete', { deleteJobId, workshopId }, { jobId: deleteJobId });
      return deleteJobId;
    } catch {
      await this.infra.db.wallpaper.updateMany({ where: { workshopId, status: 'deleting' }, data: { status: 'downloaded' } });
      throw new ServiceUnavailableException({ code: 'QUEUE_UNAVAILABLE', message: '删除队列不可用，请稍后重试' });
    }
  }
  private async enqueueDownload(job: { id: string; workshopId: string }): Promise<void> {
    try {
      await this.infra.downloads.add('download', { jobId: job.id, workshopId: job.workshopId }, { jobId: job.id, attempts: 1, removeOnComplete: 100, removeOnFail: 100 });
    } catch {
      await this.infra.db.$transaction(async (tx) => {
        const changed = await tx.downloadJob.updateMany({ where: { id: job.id, status: 'queued' }, data: { status: 'failed', activeWorkshopId: null, errorCode: 'QUEUE_UNAVAILABLE', errorMessage: '下载队列不可用，请稍后重试', finishedAt: new Date() } });
        if (changed.count) await tx.wallpaper.updateMany({ where: { workshopId: job.workshopId, status: 'queued' }, data: { status: 'not_downloaded', lastErrorCode: 'QUEUE_UNAVAILABLE', lastErrorMessage: '下载队列不可用，请稍后重试' } });
      });
      throw new ServiceUnavailableException({ code: 'QUEUE_UNAVAILABLE', message: '下载队列不可用，请稍后重试' });
    }
  }
  private async find(id: string) { assertWorkshopId(id); const item = await this.infra.db.wallpaper.findUnique({ where: { workshopId: id } }); if (!item) throw new NotFoundException('壁纸不存在'); return item; }
}
function positive(value: string, fallback: number): number { const n = Number(value); return Number.isInteger(n) && n > 0 ? n : fallback; }
