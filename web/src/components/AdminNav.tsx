import { NavLink } from 'react-router';
import styles from './AdminNav.module.css';

export function AdminNav() {
  return (
    <nav className={styles.nav} aria-label="Quản trị">
      <NavLink to="/admin" end>
        Tổng quan
      </NavLink>
      <NavLink to="/admin/movies">Phim</NavLink>
      <NavLink to="/admin/showtimes">Suất chiếu</NavLink>
      <NavLink to="/admin/combos">Combo</NavLink>
    </nav>
  );
}
