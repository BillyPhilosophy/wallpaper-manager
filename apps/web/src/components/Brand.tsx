import { Link } from 'react-router-dom';
import { PixelTvBadge } from './PixelTvBadge';

export function Brand({ className = 'brand', onClick }: { className?: string; onClick?: () => void }) {
  return <Link className={className} to="/" aria-label="Wallpaper Atelier 首页" onClick={onClick}><PixelTvBadge size={28}/><span className="brand-word"><strong>Wallpaper</strong> <em>Atelier</em></span></Link>;
}
