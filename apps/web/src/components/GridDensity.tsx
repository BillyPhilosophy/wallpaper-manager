import { useState } from 'react';

export type GridDensity = 'comfortable' | 'compact';
const storageKey = 'wallpaper-grid-density';

export function useGridDensity() {
  const [density, setDensityState] = useState<GridDensity>(() => {
    try { return localStorage.getItem(storageKey) === 'compact' ? 'compact' : 'comfortable'; } catch { return 'comfortable'; }
  });
  const setDensity = (next: GridDensity) => {
    setDensityState(next);
    try { localStorage.setItem(storageKey, next); } catch { }
  };
  return [density, setDensity] as const;
}

export function DensityControl({ value, onChange }: { value: GridDensity; onChange: (value: GridDensity) => void }) {
  return <div className="density-control" role="group" aria-label="缩略图密度">
    <button type="button" className={value === 'comfortable' ? 'is-selected' : ''} aria-pressed={value === 'comfortable'} onClick={() => onChange('comfortable')}>舒适</button>
    <button type="button" className={value === 'compact' ? 'is-selected' : ''} aria-pressed={value === 'compact'} onClick={() => onChange('compact')}>紧凑</button>
  </div>;
}
