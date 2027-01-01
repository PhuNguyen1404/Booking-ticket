import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import { ErrorState, Loading } from '../components/QueryState';
import { useAuth } from './AuthContext';

export function RequireAuth({ role, children }: { role?: 'Admin'; children: ReactNode }) {
  const { user, status, sessionError, recheck } = useAuth();
  const location = useLocation();

  if (status === 'loading') return <Loading />;

  // Not knowing who the user is (server down) must not look like being signed out.
  if (status === 'unknown') return <ErrorState error={sessionError} onRetry={recheck} />;

  if (!user) {
    const returnTo = encodeURIComponent(location.pathname + location.search);
    return <Navigate to={`/login?returnTo=${returnTo}`} replace />;
  }

  if (role && user.role !== role) {
    return <p role="alert">Bạn không có quyền truy cập</p>;
  }

  return children;
}
