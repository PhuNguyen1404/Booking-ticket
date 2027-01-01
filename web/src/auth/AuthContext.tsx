import { useQuery, useQueryClient } from '@tanstack/react-query';
import { createContext, useCallback, useContext, useEffect, useMemo, type ReactNode } from 'react';
import { ApiError, apiFetch, setUnauthorizedHandler } from '../api/client';
import type { UserDto } from '../api/types';

// 'anonymous' only when the server said so (401 from /me, or after logout);
// 'unknown' when /me failed otherwise (network, 5xx, timeout) and there is no earlier answer.
type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'unknown';

interface AuthValue {
  user: UserDto | null;
  status: AuthStatus;
  // Why the session could not be checked; null unless status is 'unknown'.
  sessionError: unknown;
  // Asks /api/auth/me again.
  recheck(): void;
  login(email: string, password: string): Promise<void>;
  register(email: string, password: string, fullName: string): Promise<void>;
  logout(): Promise<void>;
}

const ME_KEY = ['me'];

const AuthContext = createContext<AuthValue | null>(null);

async function fetchMe(signal: AbortSignal): Promise<UserDto | null> {
  try {
    return await apiFetch<UserDto>('/api/auth/me', { signal });
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null;
    throw error;
  }
}

// The session lives in an HttpOnly cookie; nothing here ever reads or stores the token.
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const me = useQuery({ queryKey: ME_KEY, queryFn: ({ signal }) => fetchMe(signal) });

  useEffect(() => {
    setUnauthorizedHandler(() => queryClient.setQueryData(ME_KEY, null));
    return () => setUnauthorizedHandler(() => {});
  }, [queryClient]);

  // A failed /me is not asked again by itself; once any other request gets an answer the server is
  // back, so the session is checked again instead of staying unknown until a reload.
  useEffect(
    () =>
      queryClient.getQueryCache().subscribe((event) => {
        if (event.type !== 'updated' || event.action.type !== 'success') return;
        if (event.query.queryKey[0] === ME_KEY[0]) return;

        const meState = queryClient.getQueryState(ME_KEY);
        if (meState?.status === 'error' && meState.data === undefined && meState.fetchStatus === 'idle') {
          void queryClient.refetchQueries({ queryKey: ME_KEY });
        }
      }),
    [queryClient],
  );

  const recheck = useCallback(() => void queryClient.refetchQueries({ queryKey: ME_KEY }), [queryClient]);

  // Switches the signed-in user and drops whatever was cached for the previous one.
  // The ['me'] query itself is kept: clearing it would detach the observer above.
  const replaceUser = useCallback(
    async (user: UserDto | null) => {
      // A /me request still in flight would otherwise overwrite the new value.
      await queryClient.cancelQueries({ queryKey: ME_KEY });
      queryClient.setQueryData(ME_KEY, user);
      queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== ME_KEY[0] });
    },
    [queryClient],
  );

  const login = useCallback(
    async (email: string, password: string) => {
      const result = await apiFetch<{ user: UserDto }>('/api/auth/login', {
        method: 'POST',
        body: { email, password },
      });
      await replaceUser(result.user);
    },
    [replaceUser],
  );

  const register = useCallback(
    async (email: string, password: string, fullName: string) => {
      await apiFetch<UserDto>('/api/auth/register', { method: 'POST', body: { email, password, fullName } });
      await login(email, password);
    },
    [login],
  );

  const logout = useCallback(async () => {
    await apiFetch<void>('/api/auth/logout', { method: 'POST' });
    await replaceUser(null);
    queryClient.getMutationCache().clear();
  }, [queryClient, replaceUser]);

  const user = me.data ?? null;
  const status = sessionStatus(me.data, me.isError, me.isFetching);
  const sessionError = status === 'unknown' ? me.error : null;

  const value = useMemo<AuthValue>(
    () => ({ user, status, sessionError, recheck, login, register, logout }),
    [user, status, sessionError, recheck, login, register, logout],
  );

  return <AuthContext value={value}>{children}</AuthContext>;
}

function sessionStatus(data: UserDto | null | undefined, isError: boolean, isFetching: boolean): AuthStatus {
  if (data) return 'authenticated';
  // null is an answer from the server (401 or logout); undefined means there has been none yet.
  if (data === null) return 'anonymous';
  return isError && !isFetching ? 'unknown' : 'loading';
}

export function useAuth(): AuthValue {
  const value = useContext(AuthContext);
  if (!value) throw new Error('useAuth must be used inside AuthProvider');
  return value;
}
