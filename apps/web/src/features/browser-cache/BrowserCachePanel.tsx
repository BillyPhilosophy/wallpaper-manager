import { useEffect, useState } from 'react';
import { useBrowserCache } from './BrowserCacheContext';

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  if (bytes < 1024 * 1024 * 1024) return `${(bytes / 1024 / 1024).toFixed(1)} MB`;
  return `${(bytes / 1024 / 1024 / 1024).toFixed(2)} GB`;
}

export function BrowserCachePanel() {
  const { enabled, supported, error, usage, setEnabled, refreshUsage, clear } = useBrowserCache();
  const [clearing, setClearing] = useState(false);
  useEffect(() => { void refreshUsage(); }, [refreshUsage]);
  const runClear = async () => {
    setClearing(true);
    try { await clear(); await refreshUsage(); }
    finally { setClearing(false); }
  };
  return <article className="settings-card cut-panel">
    <h2>壁纸资源缓存</h2>
    <p>默认关闭。开启后会在当前浏览器缓存访问过的视频预览、动态背景和 Scene / Web 壁纸资源，再次打开更快；空间不足时自动淘汰最久未使用的文件。</p>
    <label className="content-filter-toggle"><input type="checkbox" role="switch" checked={enabled && supported} disabled={!supported} onChange={(event) => setEnabled(event.target.checked)}/>缓存壁纸资源到本浏览器</label>
    {!supported && <p>当前浏览器不支持 Service Worker 或 Cache Storage，无法管理已有缓存。</p>}
    <div className="setting-row"><span>缓存占用</span><strong>{formatBytes(usage.bytes)} · {usage.entries} 个文件</strong></div>
    <button type="button" className="secondary" disabled={!supported || clearing} onClick={() => void runClear()}>{clearing ? '正在清除…' : '清除浏览器缓存'}</button>
    <p>清除仅释放当前设备和浏览器中的壁纸缓存，不会删除服务器壁纸。</p>
    {error && <p className="error-text">{error}</p>}
  </article>;
}
