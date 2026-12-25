import { useEffect, useState, type FormEvent } from 'react';

export function Pagination({ page, pageSize, total, loading = false, onPageChange }: { page: number; pageSize: number; total: number; loading?: boolean; onPageChange: (page: number) => void }) {
  const maxPage = Math.max(1, Math.ceil(total / pageSize));
  const [input, setInput] = useState(String(page));
  const [error, setError] = useState('');
  useEffect(() => { setInput(String(page)); }, [page]);

  const go = (next: number) => {
    if (!Number.isSafeInteger(next) || next < 1 || next > maxPage) { setError(`请输入 1 到 ${maxPage} 之间的页码`); return; }
    setError('');
    if (next === page) { setInput(String(next)); return; }
    window.scrollTo(0, 0);
    onPageChange(next);
  };
  const submit = (event: FormEvent) => { event.preventDefault(); go(Number(input)); };

  if (total <= pageSize) return null;
  return <>
    <div className="pagination" aria-label="分页">
      <button type="button" className="secondary" disabled={loading || page <= 1} onClick={() => go(page - 1)}>上一页</button>
      <form className="page-jump" onSubmit={submit}><input aria-label="页码" type="number" min="1" max={maxPage} step="1" value={input} disabled={loading} onChange={(event) => { setInput(event.target.value); setError(''); }}/><button type="submit" className="secondary" disabled={loading}>跳转</button></form>
      <span>第 {page} / {maxPage} 页 · 共 {total} 项</span>
      <button type="button" className="secondary" disabled={loading || page >= maxPage} onClick={() => go(page + 1)}>下一页</button>
    </div>
    {error && <p className="page-error" role="alert">{error}</p>}
  </>;
}
