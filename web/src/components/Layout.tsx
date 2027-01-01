import { useMutation } from '@tanstack/react-query';
import { Link, NavLink, Outlet } from 'react-router';
import { useAuth } from '../auth/AuthContext';
import { errorMessage } from '../lib/errorMessages';
import styles from './Layout.module.css';

export function Layout() {
  const { user, status, recheck, logout } = useAuth();
  const logoutMutation = useMutation({ mutationFn: logout });

  return (
    <>
      <header className={styles.header}>
        <div className={styles.bar}>
          <Link to="/" className={styles.brand}>
            <span className={styles.mark} aria-hidden="true" />
            Vé Phim
          </Link>
          <nav className={styles.nav} aria-label="Điều hướng chính">
            <NavLink to="/" end>
              Phim
            </NavLink>
            {user && <NavLink to="/me/bookings">Vé của tôi</NavLink>}
            {user?.role === 'Admin' && <NavLink to="/admin/showtimes/new">Tạo suất chiếu</NavLink>}
          </nav>
          <div className={styles.account}>
            {user && (
              <>
                <span className={styles.user}>
                  <span className={styles.avatar} aria-hidden="true">
                    {user.fullName.trim().charAt(0).toUpperCase()}
                  </span>
                  <span>{user.fullName}</span>
                </span>
                <button
                  type="button"
                  className={styles.ghost}
                  disabled={logoutMutation.isPending}
                  onClick={() => logoutMutation.mutate()}
                >
                  Đăng xuất
                </button>
                {logoutMutation.isError && (
                  <span role="alert" className={styles.error}>
                    {errorMessage(logoutMutation.error)}
                  </span>
                )}
              </>
            )}
            {status === 'anonymous' && (
              <>
                <Link to="/login">Đăng nhập</Link>
                <Link to="/register" className={styles.cta}>
                  Đăng ký
                </Link>
              </>
            )}
            {/* The cookie may still be valid: offering to sign in would claim the user is signed out. */}
            {status === 'unknown' && (
              <>
                <span className={styles.error}>Không kiểm tra được đăng nhập</span>
                <button type="button" className={styles.ghost} onClick={recheck}>
                  Thử lại
                </button>
              </>
            )}
          </div>
        </div>
      </header>
      <main className={styles.main}>
        <Outlet />
      </main>
    </>
  );
}
