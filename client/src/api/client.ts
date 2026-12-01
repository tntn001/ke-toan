/**
 * Thin fetch wrapper: attaches the access token, refreshes it once on 401, and turns
 * API errors ({ code, message }) into ApiError with a Vietnamese message.
 */
export class ApiError extends Error {
  status: number;
  code: string;
  constructor(status: number, code: string, message: string) {
    super(message);
    this.status = status;
    this.code = code;
  }
}

const SERVER_KEY = 'ketoan.serverUrl';
const TOKENS_KEY = 'ketoan.tokens';

type Tokens = { accessToken: string; refreshToken: string; expiresAt: string };

const safeGet = (k: string) => { try { return localStorage.getItem(k); } catch { return null; } };
const safeSet = (k: string, v: string | null) => {
  try { if (v === null) localStorage.removeItem(k); else localStorage.setItem(k, v); } catch { /* storage unavailable */ }
};

/** Base URL of the API server. Empty = same origin (web build served by the API, or Vite proxy in dev). */
// Bản Windows (Tauri) không chạy cùng máy chủ với API: mặc định máy chủ cài cùng máy (http://localhost:5080).
const DESKTOP_DEFAULT = typeof window !== 'undefined' && '__TAURI_INTERNALS__' in window ? 'http://localhost:5080' : '';
export const getServerUrl = () => safeGet(SERVER_KEY) ?? (import.meta.env.VITE_API_URL || DESKTOP_DEFAULT);
export const setServerUrl = (url: string) => safeSet(SERVER_KEY, url.replace(/\/+$/, '') || null);

export const getTokens = (): Tokens | null => {
  const raw = safeGet(TOKENS_KEY);
  return raw ? (JSON.parse(raw) as Tokens) : null;
};
export const setTokens = (t: Tokens | null) => safeSet(TOKENS_KEY, t ? JSON.stringify(t) : null);

let onAuthLost: () => void = () => {};
export const setOnAuthLost = (fn: () => void) => { onAuthLost = fn; };

let refreshing: Promise<boolean> | null = null;
async function tryRefresh(): Promise<boolean> {
  const t = getTokens();
  if (!t) return false;
  refreshing ??= (async () => {
    const res = await fetch(`${getServerUrl()}/api/auth/refresh`, {
      method: 'POST', headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ refreshToken: t.refreshToken }),
    });
    if (!res.ok) { setTokens(null); return false; }
    const body = await res.json();
    setTokens({ accessToken: body.accessToken, refreshToken: body.refreshToken, expiresAt: body.expiresAt });
    return true;
  })().finally(() => { refreshing = null; });
  return refreshing;
}

export async function api<T = unknown>(path: string, init: RequestInit & { json?: unknown } = {}, retry = true): Promise<T> {
  const headers = new Headers(init.headers);
  const t = getTokens();
  if (t) headers.set('authorization', `Bearer ${t.accessToken}`);
  let body = init.body;
  if (init.json !== undefined) { headers.set('content-type', 'application/json'); body = JSON.stringify(init.json); }

  let res: Response;
  try {
    res = await fetch(`${getServerUrl()}${path}`, { ...init, headers, body });
  } catch {
    throw new ApiError(0, 'network', `Không kết nối được máy chủ${getServerUrl() ? ` ${getServerUrl()}` : ''}. Kiểm tra máy chủ đang chạy và địa chỉ ở màn hình đăng nhập.`);
  }
  if (res.status === 401 && retry && t && !path.startsWith('/api/auth/login')) {
    if (await tryRefresh()) return api<T>(path, init, false);
    onAuthLost();
  }
  if (!res.ok) {
    let code = 'http_error', message = `Lỗi ${res.status}`;
    try {
      const e = await res.json();
      code = e.code ?? code;
      message = e.message ?? e.title ?? message;
      if (e.errors) message = Object.values(e.errors as Record<string, string[]>).flat().join(' ');
    } catch { /* not JSON */ }
    if (res.status === 403) message = 'Bạn không có quyền thực hiện thao tác này.';
    throw new ApiError(res.status, code, message);
  }
  if (res.status === 204) return undefined as T;
  const ct = res.headers.get('content-type') ?? '';
  return (ct.includes('json') ? res.json() : res.blob()) as Promise<T>;
}

/** Download a file response (Excel/PDF/XML export). */
export async function download(path: string, fallbackName: string) {
  const t = getTokens();
  const res = await fetch(`${getServerUrl()}${path}`, { headers: t ? { authorization: `Bearer ${t.accessToken}` } : {} });
  if (!res.ok) throw new ApiError(res.status, 'download_failed', 'Không tải được file.');
  const cd = res.headers.get('content-disposition') ?? '';
  const m = /filename\*?=(?:UTF-8'')?"?([^";]+)/i.exec(cd);
  const name = m ? decodeURIComponent(m[1]) : fallbackName;
  const url = URL.createObjectURL(await res.blob());
  const a = Object.assign(document.createElement('a'), { href: url, download: name });
  a.click();
  URL.revokeObjectURL(url);
}
