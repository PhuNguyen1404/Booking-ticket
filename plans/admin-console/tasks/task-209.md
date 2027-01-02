---
id: task-209
title: "Web: choose combos on the booking page"
group: 2
depends_on: [task-208]
files:
  - web/src/api/types.ts
  - web/src/components/ComboPicker.tsx   # new
  - web/src/components/ComboPicker.module.css   # new
  - web/src/pages/BookingPage.tsx
  - web/src/pages/BookingPage.module.css
  - web/src/pages/BookingPage.test.tsx
  - web/src/lib/errorMessages.ts
  - web/src/lib/errorMessages.test.ts
model: sonnet
risk: low
ui_verify: none
status: todo
---

## Objective
Ở trang booking, khi vé còn chờ thanh toán, khách chọn số lượng combo, thấy tổng tiền cập nhật, và combo được gửi cùng lệnh
thanh toán. Vé đã thanh toán hiện các combo đã mua.

## Definition of Done
- [ ] `types.ts`: `BookingComboDto { comboId: number; name: string; quantity: number; unitPriceVnd: number }`; `BookingDto` thêm `combos: BookingComboDto[]`. Sửa fixture trong `BookingPage.test.tsx` cho khớp.
- [ ] `ComboPicker` (props: `combos: ComboDto[]`, `quantities: Record<number, number>`, `onChange(id, qty)`, `disabled`):
  - mỗi combo một dòng có tên, mô tả, giá (`formatVnd`);
  - nút `−` và `+` có `aria-label` `Bớt <tên>` / `Thêm <tên>`; số lượng từ 0 đến 10;
  - ảnh chỉ hiện khi `imageUrl` bắt đầu bằng `https://`, có `width`, `height` và `alt` là tên combo.
- [ ] `BookingPage`, khi vé payable: tải `GET /api/combos` (query key `['combos']`) và hiện `ComboPicker` dưới danh sách ghế. Dòng `Tạm tính combo` và `Tổng thanh toán` = `booking.totalVnd` + Σ combo (TC-47).
- [ ] Bấm thanh toán gửi `{ simulateOutcome, combos: [{ comboId, quantity }] }`, chỉ gồm dòng có số lượng > 0. Không có dòng nào thì bỏ hẳn key `combos` (TC-47).
- [ ] Lỗi `COMBO_UNAVAILABLE`: hiện `errorMessage` (`Combo đã thay đổi hoặc ngừng bán, vui lòng chọn lại.`), xóa lựa chọn, refetch `['combos']` (TC-48).
- [ ] Tải combo lỗi: vẫn thanh toán được; hiện `Không tải được combo` kèm nút `Thử lại` (refetch) (TC-49).
- [ ] Vé đã Paid có `combos`: hiện mục `Combo đã mua` liệt kê `<tên> × <số lượng>` và `formatVnd(unitPriceVnd × quantity)`; không hiện `ComboPicker` (TC-50).
- [ ] `errorMessages.ts` thêm `['COMBO_UNAVAILABLE', 'Combo đã thay đổi hoặc ngừng bán, vui lòng chọn lại.']`; `errorMessages.test.ts` có case cho nó.

## Wiring
- Adds: `ComboPicker`. Called from: `BookingPage`. Reachable: `/bookings/:bookingId`.

## Context
- `booking.totalVnd` khi Pending chỉ là tiền ghế (server). Sau khi Paid thì đã gồm combo; không cộng thêm nữa.
- Số lượng chọn giữ trong state của `BookingPage`. Lỗi thanh toán khác `COMBO_UNAVAILABLE` giữ nguyên lựa chọn (WEB-16).
- Khi đang thanh toán (`busy`), `ComboPicker` bị `disabled`.

## Pattern to mirror
`web/src/pages/BookingPage.tsx` hiện có (mutation `pay`, `busy`, thông báo lỗi); `web/src/components/SeatGrid.tsx` cho component có CSS module.

## Constraints / Do NOT touch
- Không đổi luồng hủy, đếm ngược, hết hạn của `BookingPage`.

## Self-check
- In `.`: `npm --prefix web run typecheck`
- In `.`: `npm --prefix web run lint`
- In `.`: `npm --prefix web run test -- src/pages/BookingPage.test.tsx src/lib/errorMessages.test.ts`

### UI check
- App under test: `dotnet run --project src/Api` và `npm --prefix web run dev` → http://localhost:5173 (tài khoản khách)
- Steps:
  1. Chọn một phim, một suất, 2 ghế thường, bấm giữ ghế.
  2. Ở trang booking, bấm **Thêm Combo Solo** hai lần.
  3. Bấm nút thanh toán.
  4. Mở **Vé của tôi**.
- Expected:
  - Sau 2: `Tạm tính combo` là 158.000 ₫; `Tổng thanh toán` = tiền ghế + 158.000 ₫ (TC-51).
  - Sau 3: trạng thái đã thanh toán, có mục `Combo đã mua` với `Combo Solo × 2` (TC-51).
  - Sau 4: tổng của vé đã gồm combo (TC-51).
