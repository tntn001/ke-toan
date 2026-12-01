import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { api, getTokens, setOnAuthLost, setTokens } from '../api/client';

export type CurrentUser = {
  id: string; username: string; fullName: string; role: string; roleName: string; permissions: string[];
};

type AuthState = {
  user: CurrentUser | null;
  loading: boolean;
  login: (username: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  can: (perm: string) => boolean;
};

const Ctx = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    setOnAuthLost(() => { setTokens(null); setUser(null); });
    if (!getTokens()) { setLoading(false); return; }
    api<CurrentUser>('/api/auth/me').then(setUser).catch(() => setTokens(null)).finally(() => setLoading(false));
  }, []);

  const login = useCallback(async (username: string, password: string) => {
    const r = await api<{ accessToken: string; refreshToken: string; expiresAt: string; user: CurrentUser }>(
      '/api/auth/login', { method: 'POST', json: { username, password } });
    setTokens({ accessToken: r.accessToken, refreshToken: r.refreshToken, expiresAt: r.expiresAt });
    setUser(r.user);
  }, []);

  const logout = useCallback(async () => {
    const t = getTokens();
    if (t) await api('/api/auth/logout', { method: 'POST', json: { refreshToken: t.refreshToken } }).catch(() => {});
    setTokens(null);
    setUser(null);
  }, []);

  const can = useCallback((perm: string) => !!user?.permissions.includes(perm), [user]);

  return <Ctx.Provider value={{ user, loading, login, logout, can }}>{children}</Ctx.Provider>;
}

export function useAuth() {
  const v = useContext(Ctx);
  if (!v) throw new Error('useAuth outside AuthProvider');
  return v;
}
