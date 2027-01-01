---
id: task-011
title: Web scaffold, API client, auth and routing
group: 4
depends_on: [task-010]
files:
  - web/package.json   # new
  - web/package-lock.json   # new
  - web/index.html   # new
  - web/vite.config.ts   # new
  - web/tsconfig.json   # new
  - web/tsconfig.app.json   # new
  - web/tsconfig.node.json   # new
  - web/eslint.config.js   # new
  - web/src/main.tsx   # new
  - web/src/App.tsx   # new
  - web/src/index.css   # new
  - web/src/vite-env.d.ts   # new
  - web/src/test/setup.ts   # new
  - web/src/api/client.ts   # new
  - web/src/api/client.test.ts   # new
  - web/src/api/types.ts   # new
  - web/src/auth/AuthContext.tsx   # new
  - web/src/auth/RequireAuth.tsx   # new
  - web/src/lib/format.ts   # new
  - web/src/lib/errorMessages.ts   # new
  - web/src/lib/returnTo.ts   # new
  - web/src/lib/returnTo.test.ts   # new
  - web/src/components/Layout.tsx   # new
  - web/src/components/Layout.module.css   # new
  - web/src/components/QueryState.tsx   # new
  - web/src/pages/LoginPage.tsx   # new
  - web/src/pages/RegisterPage.tsx   # new
  - web/src/pages/AuthForm.module.css   # new
  - web/src/pages/NotFoundPage.tsx   # new
  - web/src/pages/MoviesPage.tsx   # new
  - web/src/pages/MovieShowtimesPage.tsx   # new
  - web/src/pages/SeatMapPage.tsx   # new
  - web/src/pages/BookingPage.tsx   # new
  - web/src/pages/MyBookingsPage.tsx   # new
  - web/src/pages/AdminShowtimePage.tsx   # new
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Dựng app React + TypeScript (Vite) trong `web/`, với mọi thứ các trang dùng chung: API client và lỗi, kiểu DTO, đăng nhập
bằng cookie, định tuyến, layout, trang đăng nhập/đăng ký. Các trang nghiệp vụ là stub để task-012…014 viết song song.

## Definition of Done
- [x] `npm run typecheck`, `npm run lint`, `npm run test`, `npm run build` trong `web/` đều xanh.
- [x] `apiFetch` đổi 409 ProblemDetails thành `ApiError { code: 'SEAT_UNAVAILABLE', status: 409, retryable: true, extensions.unavailableSeatIds }`; `fetch` reject → `NETWORK_ERROR`; 401 ngoài `/api/auth/login|me` gọi handler đã đặt (TC-51).
- [x] `safeReturnTo`: `/me/bookings` → giữ; `//evil.com`, `/\evil.com`, `https://evil.com`, `null` → `/` (TC-59, test).
- [x] Đăng ký email trùng hiện `Email đã được sử dụng` dưới ô Email; đăng nhập sai hiện `Email hoặc mật khẩu không đúng`; đăng nhập đúng từ `/login?returnTo=/me/bookings` tới `/me/bookings` (TC-59).
- [x] Tải lại trang vẫn đăng nhập (GET `/api/auth/me`); **Đăng xuất** xong mở `/me/bookings` bị chuyển tới `/login` (TC-60).
- [x] Nút gửi của form bị khóa khi đang gửi; lỗi server không xóa dữ liệu đã nhập.

## Wiring
- Adds: app web và mọi shared name ở SYSTEM-CONTEXT.md § Web shared names.
- Called from: `index.html` → `src/main.tsx` → `<App />`. Các trang stub được `App.tsx` định tuyến; task-012/013/014 thay nội dung.
- Reachable from: `npm run dev` → http://localhost:5173.

## Context
**Tạo project bằng tay** (không dùng `npm create` — tránh hỏi đáp tương tác). Trong `web/`:
```
npm init -y
npm install react react-dom react-router @tanstack/react-query
npm install -D vite @vitejs/plugin-react typescript @types/react @types/react-dom eslint @eslint/js typescript-eslint eslint-plugin-react-hooks eslint-plugin-react-refresh globals vitest jsdom @testing-library/react @testing-library/jest-dom @testing-library/user-event
```
`package.json`: `"private": true`, `"type": "module"`, scripts: `dev: vite`, `build: tsc -b && vite build`, `typecheck: tsc -b`,
`lint: eslint .`, `test: vitest run`. Xóa các field `main`, `keywords`… do `npm init` sinh.
- tsconfig theo bố cục chuẩn của template Vite react-ts (`tsconfig.json` references `tsconfig.app.json` + `tsconfig.node.json`;
  app: `strict`, `noEmit`, `jsx: react-jsx`, `moduleResolution: bundler`, `types: ["vitest/globals", "@testing-library/jest-dom"]`).
- `vite.config.ts` (import `defineConfig` từ `vitest/config`): plugin react; `server: { port: 5173, proxy: { '/api': 'http://localhost:5080' } }`;
  `test: { environment: 'jsdom', globals: true, setupFiles: './src/test/setup.ts' }`. `setup.ts`: `import '@testing-library/jest-dom/vitest'`.
- `eslint.config.js`: flat config của template Vite (js recommended, typescript-eslint recommended, react-hooks recommended,
  react-refresh `only-export-components` warn), `ignores: ['dist']`.

**api/client.ts**: đúng § Web shared names. `apiFetch` đặt `Content-Type: application/json` khi có body, `Accept: application/json`,
`credentials: 'same-origin'`. Lỗi: đọc JSON nếu `content-type` chứa `json` và có `code` → `ApiError` từ `code`, `status`, `retryable`,
`errors` (→ `fieldErrors`, key đổi chữ đầu thành thường), các key còn lại → `extensions`, `message` = `title`. Không có → `HTTP_ERROR`.
**api/types.ts**: mọi DTO ở SYSTEM-CONTEXT.md § Contracts, `id` booking là `string`, thời gian là `string` ISO.

**QueryClient** (trong `main.tsx`): `queries.retry = (count, err) => err instanceof ApiError && err.retryable && count < 2`;
`queries.refetchOnWindowFocus = false`; `mutations.retry = false`.

**AuthContext**: query `['me']` gọi `/api/auth/me`; 401 → user null (không phải lỗi). `login` → POST login, rồi `setQueryData(['me'], user)`.
`register` → POST register rồi `login`. `logout` → POST logout, `queryClient.clear()`, `setQueryData(['me'], null)`.
`setUnauthorizedHandler` trong provider: đặt `['me']` = null (RequireAuth tự chuyển trang). Không lưu token ở đâu trong JS (WEB-2).

**errorMessages.ts** — `errorMessage(err)`: `ApiError` theo `code`:
`SEAT_UNAVAILABLE` `Một số ghế vừa có người giữ, vui lòng chọn lại` · `INVALID_CREDENTIALS` `Email hoặc mật khẩu không đúng` ·
`EMAIL_TAKEN` `Email đã được sử dụng` · `BOOKING_EXPIRED` `Đã hết thời gian giữ ghế` · `BOOKING_NOT_PENDING` `Vé không còn chờ thanh toán` ·
`PAYMENT_DECLINED` `Thanh toán bị từ chối, bạn có thể thử lại` · `PAYMENT_PROVIDER_ERROR` `Cổng thanh toán đang lỗi, vui lòng thử lại` ·
`CANCEL_WINDOW_CLOSED` `Đã quá hạn hủy vé (30 phút trước giờ chiếu)` · `SHOWTIME_CLOSED` `Suất chiếu đã bắt đầu` ·
`SHOWTIME_OVERLAP` `Phòng đã có suất chiếu trong khung giờ này` · `TOO_MANY_REQUESTS` `Bạn thao tác quá nhanh, vui lòng thử lại sau` ·
`NETWORK_ERROR` `Không kết nối được máy chủ` · `UNAUTHORIZED` `Vui lòng đăng nhập` · `FORBIDDEN` `Bạn không có quyền truy cập` ·
`NOT_FOUND` `Không tìm thấy dữ liệu` · `VALIDATION_FAILED` `Dữ liệu không hợp lệ` · `INTERNAL_ERROR`, `HTTP_ERROR`, khác `Máy chủ gặp lỗi, vui lòng thử lại`.
Không phải `ApiError` → `Đã có lỗi xảy ra`.

**Layout**: header nav — **Phim** (`/`), **Vé của tôi** (`/me/bookings`, khi đăng nhập), **Tạo suất chiếu** (khi role Admin),
bên phải tên người dùng + nút **Đăng xuất**, hoặc **Đăng nhập** / **Đăng ký**; `<Outlet />`. Đang tải `['me']` → không nhấp nháy nút.

**LoginPage / RegisterPage**: `<form>` có `<label>` cho mỗi ô (`Email`, `Mật khẩu`, `Họ tên`), lỗi field từ `fieldErrors` hiện
ngay dưới ô với `aria-describedby`; lỗi chung trong `role="alert"`. Nút **Đăng nhập** / **Đăng ký** disabled khi đang gửi.
Thành công → `navigate(safeReturnTo(searchParams.get('returnTo')), { replace: true })`. `EMAIL_TAKEN` hiện dưới ô Email.

**Stub** cho `MoviesPage`, `MovieShowtimesPage`, `SeatMapPage`, `BookingPage`, `MyBookingsPage`, `AdminShowtimePage`:
`export function XPage() { return <p>Đang xây dựng</p>; }` — task-012/013/014 thay thế.
**NotFoundPage**: `Không tìm thấy trang` + link về **Phim**.

**index.css**: token màu/khoảng cách (`--color-bg`, `--color-text`, `--color-primary`, `--color-danger`, `--color-muted`,
`--space-1..4`, `--radius`) + style nền, focus ring rõ; không style riêng trang.

## Constraints / Do NOT touch
- Không đụng thư mục ngoài `web/`. Không thêm thư viện UI, state store, axios.
- Không chèn HTML từ dữ liệu (`dangerouslySetInnerHTML`) (WEB-1).

## Self-check
- Trong `web/`: `npm run typecheck` · `npm run lint` · `npx vitest run src/api/client.test.ts src/lib/returnTo.test.ts`

### UI check
- App under test: gốc repo `dotnet run --project src/Api` (user-secrets như docs/getting-started.md), rồi trong `web/` `npm run dev` → http://localhost:5173/register
- Steps:
  1. Điền **Email** `khach1@test.local`, **Mật khẩu** `Passw0rd!`, **Họ tên** `Khách Một`, bấm **Đăng ký**.
  2. Bấm **Đăng xuất**, mở http://localhost:5173/register, đăng ký lại cùng email.
  3. Mở http://localhost:5173/login?returnTo=/me/bookings, nhập mật khẩu sai, bấm **Đăng nhập**; rồi nhập đúng, bấm **Đăng nhập**.
  4. Tải lại trang (F5).
  5. Bấm **Đăng xuất**, mở http://localhost:5173/me/bookings.
  6. Mở http://localhost:5173/login?returnTo=//evil.com và đăng nhập đúng.
- Expected: sau 1 header hiện `Khách Một`; sau 2 `Email đã được sử dụng` dưới ô Email, dữ liệu đã nhập còn nguyên; sau 3
  `Email hoặc mật khẩu không đúng`, rồi tới `/me/bookings`; sau 4 vẫn thấy `Khách Một` (TC-60); sau 5 ở trang `/login` (TC-60);
  sau 6 ở `/` (TC-59).
