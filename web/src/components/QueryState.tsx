import { Link } from 'react-router';
import { isNotFound } from '../api/client';
import { errorMessage } from '../lib/errorMessages';
import styles from './QueryState.module.css';

export function Loading() {
  return (
    <p role="status" className={styles.loading}>
      <span className={styles.spinner} aria-hidden="true" />
      Đang tải…
    </p>
  );
}

export function NotFoundState() {
  return (
    <div role="alert" className={`card ${styles.state}`}>
      <p className={styles.title}>Không tìm thấy dữ liệu</p>
      <Link to="/">Phim</Link>
    </div>
  );
}

export function ErrorState({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  // A 404 (unknown id, someone else's booking) gets the same answer however often it is asked.
  if (isNotFound(error)) return <NotFoundState />;

  return (
    <div role="alert" className={`card ${styles.state}`}>
      <h2 className={styles.title}>Không tải được dữ liệu</h2>
      <p className="muted">{errorMessage(error)}</p>
      <button type="button" onClick={onRetry}>
        Thử lại
      </button>
    </div>
  );
}
