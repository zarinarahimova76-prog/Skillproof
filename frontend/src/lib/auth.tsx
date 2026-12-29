import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { SESSION_EXPIRED, client, tokens, unwrap, type Role, type Schemas } from "../api/client";

type User = Schemas["Auth.CurrentUserDto"];

export type AccountType = "candidate" | "employer";

interface AuthState {
  user: User | null;
  loading: boolean;
  login(email: string, password: string): Promise<User>;
  loginWithGoogle(credential: string, accountType?: AccountType): Promise<User>;
  logout(): Promise<void>;
  reloadUser(): Promise<void>;
  hasRole(...roles: Role[]): boolean;
}

const Ctx = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(!!tokens.access || !!tokens.refresh);

  const reloadUser = useCallback(async () => {
    try {
      setUser(await unwrap(client.GET("/api/v1/auth/me")));
    } catch {
      tokens.clear();
      setUser(null);
    }
  }, []);

  useEffect(() => {
    if (tokens.access || tokens.refresh) reloadUser().finally(() => setLoading(false));
    const expired = () => setUser(null);
    window.addEventListener(SESSION_EXPIRED, expired);
    return () => window.removeEventListener(SESSION_EXPIRED, expired);
  }, [reloadUser]);

  const login = useCallback(async (email: string, password: string) => {
    const res = await unwrap(client.POST("/api/v1/auth/login", { body: { email, password } }));
    tokens.set(res.accessToken!, res.refreshToken!);
    setUser(res.user);
    return res.user;
  }, []);

  const loginWithGoogle = useCallback(async (credential: string, accountType?: AccountType) => {
    const res = await unwrap(client.POST("/api/v1/auth/google", { body: { credential, accountType: accountType ?? null } }));
    tokens.set(res.accessToken!, res.refreshToken!);
    setUser(res.user);
    return res.user;
  }, []);

  const logout = useCallback(async () => {
    const refresh = tokens.refresh;
    try {
      if (refresh) await client.POST("/api/v1/auth/logout", { body: { refreshToken: refresh } });
    } finally {
      tokens.clear();
      setUser(null);
    }
  }, []);

  const value = useMemo<AuthState>(() => ({
    user, loading, login, loginWithGoogle, logout, reloadUser,
    hasRole: (...roles) => !!user && roles.some((r) => user.roles.includes(r)),
  }), [user, loading, login, loginWithGoogle, logout, reloadUser]);

  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useAuth() {
  const c = useContext(Ctx);
  if (!c) throw new Error("AuthProvider is missing");
  return c;
}

export function homeFor(): string {
  return "/home";
}
