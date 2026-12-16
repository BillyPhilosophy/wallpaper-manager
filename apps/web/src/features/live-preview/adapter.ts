import { httpSource, mount, type MountOptions as WebWallGlMountOptions, type SceneInstance } from 'webwallgl';
import type { PreviewDescriptor } from '@wallpaper-manager/contracts';
export interface PreviewQualityState { antiAliasing: string; particles: string; postProcessing: 'off' | 'low' | 'medium' | 'high'; fps: number; running: boolean }
export interface LivePreviewAdapter { mount(container: HTMLElement, descriptor: PreviewDescriptor, options?: MountOptions): Promise<void>; unmount(): Promise<void>; pause(): void; resume(): void; setVolume(volume: number): void; setFit(fit: 'contain' | 'cover'): void; getQualityState(): PreviewQualityState | null }
export interface MountOptions { fit?: 'contain' | 'cover'; fps?: number; interactive?: boolean; autoQuality?: boolean }
export class WebWallGlAdapter implements LivePreviewAdapter {
  private instance: SceneInstance | null = null;
  private pointerCleanup: (() => void) | null = null;
  async mount(container: HTMLElement, descriptor: PreviewDescriptor, mountOptions: MountOptions = {}) {
    await this.unmount(); if (!descriptor.resourceBaseUrl) throw new Error('缺少本地资源地址');
    const options: WebWallGlMountOptions = { source: httpSource(descriptor.resourceBaseUrl), fit: mountOptions.fit || 'contain', scripts: descriptor.type === 'scene', fps: mountOptions.fps || 45, autoQuality: mountOptions.autoQuality !== false, webSandbox: 'legacy' };
    const instance = await mount(container, options);
    this.instance = instance;
    // Scene 画布和 Web iframe 都支持 WebWallGL 的外部指针通道 pushPointer()。
    // 桌面壁纸窗口是鼠标穿透的（WS_EX_TRANSPARENT），收不到真实的 DOM 指针事件，
    // 只能由桌面端钩子把指针喂进来，因此两种类型都要建立这条桥。
    if (mountOptions.interactive !== false) this.bindPointer(container, instance);
  }
  private bindPointer(container: HTMLElement, instance: SceneInstance): void {
    let pending: { u: number; v: number; buttons: number; mods: number } | null = null;
    let frame = 0;
    let downAt = 0;
    let releaseTimer: number | null = null;
    const modifiers = (event: MouseEvent) =>
      (event.ctrlKey ? 1 : 0) | (event.shiftKey ? 2 : 0) | (event.altKey ? 4 : 0) | (event.metaKey ? 8 : 0);
    const flush = () => {
      frame = 0;
      if (pending) instance.pushPointer(pending.u, pending.v, pending.buttons, pending.mods);
    };
    const sample = (event: MouseEvent, buttons: number) => {
      const rect = container.getBoundingClientRect();
      pending = {
        u: Math.max(0, Math.min(1, (event.clientX - rect.left) / (rect.width || 1))),
        v: Math.max(0, Math.min(1, (event.clientY - rect.top) / (rect.height || 1))),
        buttons,
        mods: modifiers(event),
      };
      if (!frame) frame = requestAnimationFrame(flush);
    };
    const move = (event: MouseEvent) => sample(event, event.buttons & 1);
    const down = (event: MouseEvent) => { if (event.button === 0) { downAt = Date.now(); sample(event, 1); } };
    const up = (event: MouseEvent) => {
      if (event.button !== 0) return;
      if (releaseTimer !== null) window.clearTimeout(releaseTimer);
      if (Date.now() - downAt < 16) releaseTimer = window.setTimeout(() => { releaseTimer = null; sample(event, 0); }, 20);
      else sample(event, 0);
    };
    const wheel = (event: WheelEvent) => {
      instance.pushWheel(event.deltaX, event.deltaY, event.deltaMode, modifiers(event));
    };
    const leave = () => {
      pending = null;
      if (frame) cancelAnimationFrame(frame);
      frame = 0;
      instance.pointerLeave();
    };
    container.addEventListener('mousemove', move, { passive: true });
    container.addEventListener('mousedown', down, { passive: true });
    container.addEventListener('wheel', wheel, { passive: true });
    container.addEventListener('mouseleave', leave, { passive: true });
    window.addEventListener('mouseup', up, { passive: true });
    window.addEventListener('blur', leave, { passive: true });
    this.pointerCleanup = () => {
      container.removeEventListener('mousemove', move);
      container.removeEventListener('mousedown', down);
      container.removeEventListener('wheel', wheel);
      container.removeEventListener('mouseleave', leave);
      window.removeEventListener('mouseup', up);
      window.removeEventListener('blur', leave);
      if (frame) cancelAnimationFrame(frame);
      if (releaseTimer !== null) window.clearTimeout(releaseTimer);
    };
  }
  async unmount() {
    this.pointerCleanup?.(); this.pointerCleanup = null;
    const current = this.instance; this.instance = null;
    if (current) { current.release(); current.destroy({ releasePkgCache: true }); }
  }
  pause() { this.instance?.pause(); }
  resume() { this.instance?.resume(); }
  setVolume(volume: number) { this.instance?.setVolume(volume); }
  setFit(fit: 'contain' | 'cover') { this.instance?.setFit(fit); }
  getQualityState(): PreviewQualityState | null {
    const instance = this.instance;
    return instance ? { ...instance.getQuality(), fps: instance.stats.fps, running: instance.stats.running } : null;
  }
}
