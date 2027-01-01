import { Link } from 'react-router';
import { isNotFound } from '../api/client';
import { errorMessage } from '../lib/errorMessages';

export function Loading() {
  return <p role="status">Đang tải…</p>;
}

export function NotFoundState() {
  return (
    <div role="alert">
      <p>Không tìm thấy dữ liệu</p>
      <Link to="/">Phim</Link>
    </div>
  );
}

export function ErrorState({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  // A 404 (unknown id, someone else's booking) gets the same answer however often it is asked.
  if (isNotFound(error)) return <NotFoundState />;

  return (
    <div role="alert">
      <h2>Không tải được dữ liệu</h2>
      <p>{errorMessage(error)}</p>
      <button type="button" onClick={onRetry}>
        Thử lại
      </button>
    </div>
  );
}
