---
id: task-013
title: "Web: booking page with pay/cancel and my bookings"
group: 4
depends_on: [task-011]
files:
  - web/src/pages/BookingPage.tsx
  - web/src/pages/BookingPage.module.css   # new
  - web/src/pages/MyBookingsPage.tsx
  - web/src/components/Countdown.tsx   # new
  - web/src/lib/countdown.ts   # new
  - web/src/lib/countdown.test.ts   # new
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Trang một booking (đếm ngược giữ ghế, thanh toán giả lập, hủy) và trang danh sách vé của tôi.

## Definition of Done
- [x] `remaining(expiresAt, nowMs)` trả `{ text: '01:05', expired: false }` khi còn 65 s và `{ text: '00:00', expired: true }` khi đã qua (TC-53, test).
- [x] `/bookings/:bookingId` hiện phim, phòng, giờ chiếu, ghế, tổng tiền, trạng thái (`bookingStatusLabel`), đếm ngược khi `Pending`.
- [x] **Thanh toán** (disabled khi đang gửi hoặc hết giờ) → `Thanh toán thành công`, trạng thái `Đã thanh toán`; ô **Mô phỏng thẻ bị từ chối** → `Thanh toán bị từ chối, bạn có thể thử lại` và vẫn trả lại được (TC-57).
- [x] Đếm ngược về 0 → `Đã hết thời gian giữ ghế`, **Thanh toán** disabled (TC-58).
- [x] **Hủy vé** (Pending hoặc Paid) hỏi xác nhận `Bạn chắc chắn muốn hủy vé này?`; xong hiện `Đã hủy` và, nếu có, `Đã hoàn tiền` / `Đang hoàn tiền` (TC-61).
- [x] `/me/bookings` phân trang, mỗi dòng: phim, giờ chiếu, số ghế, tổng tiền, trạng thái, link **Xem**; trống → `Bạn chưa có vé nào` (TC-61).
- [x] Booking không có/không phải của mình (404) → `Không tìm thấy dữ liệu` (không có nút thử lại vô ích).

## Wiring
- Adds: nội dung `BookingPage`, `MyBookingsPage` (thay stub), `Countdown`, `countdown.ts`.
- Called from: `App.tsx` (task-011) đã định tuyến hai trang trong `RequireAuth` — giữ nguyên tên export.
- Reachable from: `/bookings/:bookingId` (sau khi giữ ghế, hoặc từ **Xem**), `/me/bookings` (nav **Vé của tôi**).

## Context
- Query `['booking', bookingId]` → `/api/bookings/{id}`; `['my-bookings', page]` → `/api/bookings/mine?page=&pageSize=10` (page trong URL).
- Pay: POST `/api/bookings/{id}/pay` body `{ simulateOutcome: declined ? 'Declined' : 'Success' }`. Cancel: POST `/api/bookings/{id}/cancel`.
  Sau mỗi mutation (thành công hay lỗi `BOOKING_EXPIRED`/`BOOKING_NOT_PENDING`): `setQueryData(['booking', id], dto)` khi có dto,
  và `invalidateQueries` cho `['booking', id]`, `['my-bookings']`, `['seats', showtimeId]` (REACT-6).
- Lỗi mutation: `errorMessage(err)` trong `role="alert"` cạnh nút. `CANCEL_WINDOW_CLOSED` hiện nguyên câu của task-011.
- `countdown.ts` (thuần): `remaining(expiresAtIso: string, nowMs: number): { text: string; expired: boolean }`, định dạng `mm:ss`, làm tròn xuống giây.
- `Countdown` props `expiresAt`, `onExpired()`: `setInterval` 1 s, dọn khi unmount/đổi `expiresAt` (REACT-1), gọi `onExpired` đúng một lần.
  Có `aria-live="polite"` chỉ cho mốc phút (không đọc mỗi giây). Đồng hồ máy khách chỉ để hiển thị; server vẫn quyết định.
- Khi hết giờ: `invalidateQueries(['booking', id])` để lấy trạng thái thật (`Expired`).
- Hủy từ danh sách không cần: chỉ trên trang booking.

## Constraints / Do NOT touch
- Không sửa `App.tsx`, `api/*`, `auth/*`, `lib/format.ts`, `lib/errorMessages.ts`, `index.css`, các trang của task-012/014.

## Self-check
- Trong `web/`: `npm run typecheck` · `npx eslint src/pages src/components src/lib` · `npx vitest run src/lib/countdown.test.ts`

### UI check
- App under test: gốc repo `dotnet run --project src/Api`; trong `web/` `npm run dev`; đăng nhập rồi giữ 2 ghế như UI check của task-012 để tới http://localhost:5173/bookings/<id>
- Steps:
  1. Tích **Mô phỏng thẻ bị từ chối**, bấm **Thanh toán**.
  2. Bỏ tích, bấm **Thanh toán** (bấm nhanh hai lần).
  3. Bấm **Hủy vé**, xác nhận.
  4. Bấm **Vé của tôi**.
  5. Giữ ghế cho một booking mới, không làm gì tới khi đếm ngược về `00:00` (hoặc đặt `Booking:HoldMinutes` = 1 bằng user-secrets trước khi chạy API).
- Expected: sau 1 `Thanh toán bị từ chối, bạn có thể thử lại`, trạng thái vẫn `Chờ thanh toán`; sau 2 nút bị khóa khi đang gửi,
  rồi `Thanh toán thành công` và `Đã thanh toán` (TC-57); sau 3 `Đã hủy` và `Đã hoàn tiền`; sau 4 danh sách có vé đó với `Đã hủy` (TC-61);
  sau 5 `Đã hết thời gian giữ ghế`, **Thanh toán** bị khóa, trạng thái thành `Đã hết hạn` (TC-58).
