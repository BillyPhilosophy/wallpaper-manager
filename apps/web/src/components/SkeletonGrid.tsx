export function SkeletonGrid({ label, count = 8 }: { label: string; count?: number }) {
  return <div className="loading-skeleton" role="status"><div className="skeleton-grid" aria-hidden="true">{Array.from({ length: count }, (_, index) => <div className="skeleton-item" key={index}><div className="skeleton-thumb"/><div className="skeleton-line skeleton-line-title"/><div className="skeleton-line skeleton-line-meta"/></div>)}</div><span>{label}</span></div>;
}
