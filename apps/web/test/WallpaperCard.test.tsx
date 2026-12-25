// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import type { WorkshopItem } from '@wallpaper-manager/contracts';
import { WallpaperCard } from '../src/components/WallpaperCard';
import { Pagination } from '../src/components/Pagination';

const item: WorkshopItem = {
  workshopId: '123', title: '暮色峡谷', description: '描述', type: 'scene', contentRating: 'everyone',
  subscribed: false, favorited: false, officialPreviewUrl: null, previewContentType: null,
  metadataJson: { file_size: 1048576, subscriptions: 12345 }, localStatus: 'not_downloaded',
};

function renderCard(props: Partial<React.ComponentProps<typeof WallpaperCard>> = {}) {
  return render(<MemoryRouter><WallpaperCard item={item} {...props}/></MemoryRouter>);
}

describe('WallpaperCard and Pagination', () => {
  afterEach(() => cleanup());

  it('keeps metadata below a 16:10 frame and routes search downloads through one action', () => {
    const onDownload = vi.fn();
    const view = renderCard({ mode: 'search', onDownload });
    expect(view.getByRole('heading', { name: '暮色峡谷' })).toBeTruthy();
    expect(view.getByText('NO. 123')).toBeTruthy();
    expect(view.container.querySelector('.wp-meta')?.textContent).toContain('场景');
    expect(view.container.querySelector('.wp-meta')?.textContent).toContain('1.0 MB');
    expect(view.container.querySelector('.wp-badges')).toBeNull();
    fireEvent.click(view.getByRole('button', { name: '下载' }));
    expect(onDownload).toHaveBeenCalledWith('123');
  });

  it('uses a compact delete action and checkbox selection instead of a red circle', () => {
    const onDelete = vi.fn();
    const onToggleSelect = vi.fn();
    const view = renderCard({ item: { ...item, localStatus: 'downloaded' }, mode: 'library', selectionMode: true, selected: true, onToggleSelect, onDelete });
    expect(view.container.querySelector('.wp-card')?.classList.contains('is-selected')).toBe(true);
    expect(view.queryByRole('button', { name: '删除' })).toBeNull();
    fireEvent.click(view.getByLabelText('选择 暮色峡谷'));
    expect(onToggleSelect).toHaveBeenCalledWith('123');
    view.rerender(<MemoryRouter><WallpaperCard item={{ ...item, localStatus: 'downloaded' }} mode="library" onDelete={onDelete}/></MemoryRouter>);
    expect(view.getByRole('button', { name: '删除' }).classList.contains('wp-quick-delete')).toBe(true);
    expect(view.container.querySelector('.wp-status-badge')?.textContent).toBe('已下载');
  });

  it('renders pagination only when total exceeds pageSize', () => {
    const view = render(<Pagination page={1} pageSize={20} total={20} onPageChange={() => {}}/>);
    expect(view.container.firstChild).toBeNull();
    view.rerender(<Pagination page={1} pageSize={20} total={21} onPageChange={() => {}}/>);
    expect(view.getByLabelText('页码')).toBeTruthy();
  });
});
