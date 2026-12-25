import { Link } from 'react-router-dom';
import type { WorkshopItem } from '@wallpaper-manager/contracts';
import { formatSize, statusLabel, typeLabel } from '../api';
import { OfficialPreview } from './OfficialPreview';
import { FavoriteButton } from './FavoriteButton';
import { WorkshopStats } from './WorkshopStats';
import { Icon } from './Icon';

export type WallpaperCardMode = 'search' | 'library' | 'subscription' | 'favorites' | 'author';

interface WallpaperCardProps {
  item: WorkshopItem;
  mode?: WallpaperCardMode;
  fileSizeBytes?: string | null;
  groups?: { id: string; name: string; color: string }[];
  onFavoriteChange?: () => void;
  onDownload?: (workshopId: string) => void;
  downloading?: boolean;
  onDelete?: (workshopId: string) => void;
  selectionMode?: boolean;
  selected?: boolean;
  onToggleSelect?: (workshopId: string) => void;
}

export function WallpaperCard({ item, mode = 'search', fileSizeBytes, onFavoriteChange, onDownload, downloading = false, onDelete, selectionMode = false, selected = false, onToggleSelect }: WallpaperCardProps) {
  const size = formatSize(fileSizeBytes ?? item.metadataJson?.file_size);
  const canDownload = !!onDownload && item.localStatus === 'not_downloaded';
  const canDelete = !!onDelete && mode === 'library';
  return <article className={`wp-card wallpaper-card${selected ? ' is-selected' : ''}${selectionMode ? ' is-selecting' : ''}`} data-glass-target="card">
    <div className="wp-thumb">
      <Link className="wp-thumb-link" to={`/wallpaper/${item.workshopId}`} aria-label={item.title}>
        <OfficialPreview url={item.officialPreviewUrl} title={item.title}/>
      </Link>
      {item.localStatus !== 'not_downloaded' && <div className="wp-badges"><span className={`wp-status-badge status-${item.localStatus}`}>{statusLabel[item.localStatus] || item.localStatus}</span></div>}
      {selectionMode ? <label className="wp-select-control"><input className="wp-select-checkbox" type="checkbox" aria-label={`选择 ${item.title}`} checked={selected} onChange={() => onToggleSelect?.(item.workshopId)}/></label> : <FavoriteButton item={item} variant="overlay" onChange={onFavoriteChange}/>}
      {!selectionMode && (canDownload || canDelete) && <div className="wp-card-actions">
        {canDownload && <button type="button" className="wp-quick-dl" aria-label={downloading ? '正在入队' : '下载'} title="下载到壁纸库" disabled={downloading} onClick={(event) => { event.stopPropagation(); onDownload(item.workshopId); }}><Icon name="download" size={16}/></button>}
        {canDelete && <button type="button" className="wp-quick-dl wp-quick-delete" aria-label="删除" title="从壁纸库删除" onClick={(event) => { event.stopPropagation(); onDelete(item.workshopId); }}><Icon name="trash" size={16}/></button>}
      </div>}
    </div>
    <Link className="wp-info" to={`/wallpaper/${item.workshopId}`}>
      <div className="wp-title-row"><h3 className="wp-title">{item.title}</h3><span className="wp-no">NO. {item.workshopId}</span></div>
      <div className="wp-meta"><span>{typeLabel[item.type]}</span>{size && <span>{size}</span>}<WorkshopStats metadata={item.metadataJson} compact/></div>
    </Link>
  </article>;
}
