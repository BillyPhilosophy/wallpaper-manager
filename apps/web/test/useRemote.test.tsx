// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, render, waitFor } from '@testing-library/react';
import { clearRemoteCache, useRemote } from '../src/hooks';

function Probe({ cacheKey, load, deps = [] }: { cacheKey: string; load: (signal: AbortSignal) => Promise<string>; deps?: unknown[] }) {
  const { data, loading, error } = useRemote(load, deps, 0, cacheKey);
  return <div><span data-testid="loading">{String(loading)}</span><span data-testid="data">{data ?? 'none'}</span><span data-testid="error">{error}</span></div>;
}

describe('useRemote stale-while-revalidate and cancellation', () => {
  afterEach(() => { cleanup(); clearRemoteCache(); });

  it('serves cached data immediately on revisit and refreshes silently in background', async () => {
    let releaseSecond: (value: string) => void = () => undefined;
    const load = vi.fn()
      .mockResolvedValueOnce('first')
      .mockReturnValueOnce(new Promise<string>((resolve) => { releaseSecond = resolve; }));
    const first = render(<Probe cacheKey="/items?page=1" load={load}/>);
    await waitFor(() => expect(first.getByTestId('data').textContent).toBe('first'));
    first.unmount();

    const second = render(<Probe cacheKey="/items?page=1" load={load}/>);
    expect(second.getByTestId('loading').textContent).toBe('false');
    expect(second.getByTestId('data').textContent).toBe('first');
    await act(async () => { releaseSecond('second'); });
    await waitFor(() => expect(second.getByTestId('data').textContent).toBe('second'));
  });

  it('does not leak previous key data while loading an uncached key', async () => {
    const load = vi.fn()
      .mockResolvedValueOnce('page-a')
      .mockImplementationOnce(() => new Promise<string>(() => undefined));
    const view = render(<Probe cacheKey="/items?page=1" load={load}/>);
    await waitFor(() => expect(view.getByTestId('data').textContent).toBe('page-a'));

    view.rerender(<Probe cacheKey="/items?page=2" load={load}/>);
    expect(view.getByTestId('data').textContent).toBe('none');
    expect(view.getByTestId('loading').textContent).toBe('true');
  });

  it('aborts in-flight requests on unmount without surfacing an error', async () => {
    let observedSignal: AbortSignal | null = null;
    const load = vi.fn((signal: AbortSignal) => new Promise<string>(() => { observedSignal = signal; }));
    const view = render(<Probe cacheKey="/slow" load={load}/>);
    expect(observedSignal!.aborted).toBe(false);
    view.unmount();
    expect(observedSignal!.aborted).toBe(true);
  });
});
