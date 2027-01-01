import { Link } from 'react-router';

export function NotFoundPage() {
  return (
    <div className="card narrow">
      <h1>Không tìm thấy trang</h1>
      <p className="muted">Đường dẫn không tồn tại hoặc đã bị đổi.</p>
      <Link to="/">Phim</Link>
    </div>
  );
}
