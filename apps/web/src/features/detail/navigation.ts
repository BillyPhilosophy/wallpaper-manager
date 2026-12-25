const key = 'wallpaper-detail-sequence';

export interface DetailSequence { ids: string[]; origin: string; label: string }

export function rememberDetailSequence(ids: string[], origin: string, label: string) {
  try { sessionStorage.setItem(key, JSON.stringify({ ids, origin, label })); } catch { }
}

export function readDetailSequence(): DetailSequence {
  try {
    const parsed = JSON.parse(sessionStorage.getItem(key) || '') as DetailSequence;
    if (Array.isArray(parsed?.ids) && typeof parsed.origin === 'string' && typeof parsed.label === 'string') return parsed;
  } catch { }
  return { ids: [], origin: '/library', label: '返回我的壁纸' };
}
