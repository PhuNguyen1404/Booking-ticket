---
id: task-104
title: Web movie detail page with cast and richer movie cards
group: 2
depends_on: [task-103]
files:
  - web/src/pages/MovieShowtimesPage.tsx
  - web/src/pages/MovieShowtimesPage.module.css
  - web/src/pages/MovieShowtimesPage.test.tsx
  - web/src/pages/MoviesPage.tsx
  - web/src/pages/MoviesPage.module.css
  - web/src/lib/format.ts
  - web/src/lib/format.test.ts
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Biến trang `/movies/:movieId` thành trang giới thiệu phim (thông tin, giới thiệu, nhân vật & diễn viên, rồi suất chiếu) và
cho thẻ phim ở trang chủ hiện năm phát hành cùng điểm IMDb.

## Definition of Done
- [x] `/movies/:movieId` gọi song song `['movie', movieId]` → GET `/api/movies/{id}` và `['movie-showtimes', movieId]` (đã có). Hiện: `<h1>` tên phim; `tagline` ngay dưới tên (nếu có); dòng tên gốc + năm (`The Shawshank Redemption · 1994`); badge nhãn tuổi, thể loại, thời lượng, `IMDb 9.3`; `Đạo diễn: …`; mục `<h2>Giới thiệu</h2>` với `description.synopsis`, tách theo `\n\n` thành nhiều `<p>`; hàng nhãn `themes` (class `badge`); mục `<h2>Điểm nổi bật</h2>` là `<ul>` các `highlights`; mục `<h2>Nhân vật & diễn viên</h2>` là `<ul>` mỗi mục gồm tên nhân vật (đậm), `do <diễn viên> thủ vai`, mô tả; rồi mục `<h2>Suất chiếu</h2>` giữ nội dung hiện có (TC-111).
- [x] Chuỗi rỗng và danh sách rỗng được coi như không có (phim cũ qua migration có `tagline: ""`, `themes: []`, `highlights: []`): không dòng tagline trống, không hàng nhãn hay mục `Điểm nổi bật` rỗng; `synopsis` rỗng → không có mục `Giới thiệu`. Có test cho trường hợp này.
- [x] Field null không sinh dòng trống hay chữ `null`; `description` null → không có mục `Giới thiệu`, nhãn chủ đề, `Điểm nổi bật`; `themes`/`highlights` rỗng → bỏ phần tương ứng; `cast` rỗng → `Chưa có thông tin diễn viên` (TC-112).
- [x] Chi tiết 404 → `Không tìm thấy dữ liệu` (qua `<ErrorState>`); lỗi khác → `Không tải được dữ liệu` + **Thử lại**; suất chiếu lỗi riêng thì chỉ mục suất chiếu hiện lỗi, phần giới thiệu vẫn hiện (TC-113).
- [x] Thẻ phim ở `/`: dòng meta hiện năm (nếu có) và badge `IMDb 9.3` (nếu có `imdbRating`); `description.tagline` hiện dưới tên phim, tối đa 2 dòng (`line-clamp`) (TC-114).
- [x] `formatImdbRating(n: number): string` trong `lib/format.ts` → `9.3` (luôn 1 chữ số thập phân, dấu chấm); test trong `format.test.ts`.
- [x] `MovieShowtimesPage.test.tsx` cập nhật stub API cho route chi tiết và thêm test TC-111, TC-112, TC-113; test cũ vẫn chạy.

## Wiring
- Adds: phần giới thiệu trong `MovieShowtimesPage` (giữ tên file/export để không đổi route trong `App.tsx`).
- Reachable from: bấm thẻ phim ở `/` → `/movies/:movieId`.

## Context
- Bố cục gợi ý (dùng token và class có sẵn, xem SYSTEM-CONTEXT.md § Conventions):
  - Khối đầu trang nền `var(--color-inverse)`, chữ `var(--color-text-on-inverse)`, bo `var(--radius-lg)` — giống hero ở `MoviesPage.module.css` (`.hero`): tên phim, tên gốc · năm (màu `--color-text-on-inverse-muted`), hàng badge, đạo diễn.
  - `Giới thiệu`: đoạn văn trong `.card`, `max-width: 65ch`.
  - `Nhân vật & diễn viên`: lưới thẻ (`repeat(auto-fill, minmax(15rem, 1fr))`), mỗi thẻ có ô tròn chữ cái đầu tên nhân vật (nền `--palette-periwinkle`, chữ `--color-inverse`) giống `.avatar` trong `Layout.module.css`.
  - `Suất chiếu`: giữ markup/CSS hiện tại.
- Link quay lại `← Tất cả phim` giữ nguyên.
- Giữ link suất chiếu chứa tên phòng (test cũ tìm `link` theo `/Phòng 1/`).

## Rules for this task
- Không viết cứng màu hay px lẻ; chỉ token trong `web/src/index.css`. Không dùng emoji. Không `dangerouslySetInnerHTML`.

## Constraints / Do NOT touch
- Không đổi `App.tsx`, `SeatMapPage`, backend.

## Self-check
- Trong `web/`: `npm run typecheck` · `npx eslint src/pages src/lib src/api` · `npx vitest run src/pages/MovieShowtimesPage.test.tsx src/lib/format.test.ts`

### UI check
- App under test: xóa `src/Api/cinemabooking.dev.db` (và `-shm`, `-wal`), gốc repo `dotnet run --project src/Api`; trong `web/` `npm run dev` → http://localhost:5173/
- Steps:
  1. Xem trang chủ.
  2. Bấm thẻ **Nhà tù Shawshank**.
  3. Cuộn xuống mục **Nhân vật & diễn viên** và **Suất chiếu**.
  4. Thu cửa sổ còn rộng 375px.
- Expected: sau 1, 10 thẻ phim, thẻ hiện năm, `IMDb 9.3` và tagline; sau 2, thấy tagline, `The Shawshank Redemption · 1994`, `Đạo diễn: Frank Darabont`, mục `Giới thiệu` nhiều đoạn, nhãn chủ đề, mục `Điểm nổi bật`; sau 3, 6 thẻ nhân vật bắt đầu bằng `Andy Dufresne` do `Tim Robbins` thủ vai, và danh sách suất chiếu; sau 4, bố cục không tràn ngang (TC-115).
