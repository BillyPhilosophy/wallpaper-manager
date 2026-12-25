export function PixelTvBadge({ size = 28, className = '' }: { size?: number; className?: string }) {
  return <svg className={`pixel-tv ${className}`} width={size} height={size} viewBox="0 0 32 32" shapeRendering="crispEdges" aria-hidden="true">
    <rect x="10" y="2" width="2" height="4" fill="var(--text-secondary)"/>
    <rect x="8" y="0" width="2" height="2" fill="var(--text-secondary)"/>
    <rect x="20" y="2" width="2" height="4" fill="var(--text-secondary)"/>
    <rect x="22" y="0" width="2" height="2" fill="var(--text-secondary)"/>
    <rect x="2" y="6" width="28" height="24" fill="var(--text-secondary)"/>
    <rect x="4" y="8" width="24" height="20" fill="var(--bg-surface-2)"/>
    <rect x="5" y="10" width="19" height="14" fill="var(--bg-canvas)"/>
    <rect x="7" y="12" width="9" height="2" fill="var(--accent)"/>
    <rect x="7" y="16" width="14" height="2" fill="var(--accent)"/>
    <rect x="7" y="20" width="6" height="2" fill="var(--accent)"/>
    <rect x="15" y="20" width="4" height="2" fill="var(--text-secondary)"/>
    <rect x="26" y="10" width="1" height="4" fill="var(--accent)"/>
    <rect x="26" y="17" width="1" height="2" fill="var(--text-primary)"/>
    <rect x="26" y="21" width="1" height="2" fill="var(--text-primary)"/>
    <rect x="6" y="30" width="4" height="2" fill="var(--text-secondary)"/>
    <rect x="22" y="30" width="4" height="2" fill="var(--text-secondary)"/>
  </svg>;
}
