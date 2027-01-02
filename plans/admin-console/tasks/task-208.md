---
id: task-208
title: "Web: admin combos page"
group: 2
depends_on: []
files:
  - web/src/api/types.ts
  - web/src/App.tsx
  - web/src/components/AdminNav.tsx
  - web/src/pages/AdminCombosPage.tsx   # new
  - web/src/pages/AdminCombosPage.module.css   # new
  - web/src/pages/AdminCombosPage.test.tsx   # new
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Trang `/admin/combos` để admin thêm, sửa, ẩn, hiện và xóa combo bắp nước.

## Definition of Done
- [x] `types.ts` có `ComboDto`, `AdminComboDto`, `SaveComboRequest` (camelCase, như § Shared names). Không đổi `BookingDto` (task-209 làm).
- [x] `AdminNav` thêm `Combo` (`/admin/combos`). `App.tsx` thêm route `/admin/combos` bọc `RequireAuth role="Admin"`.
- [x] Trang có `AdminNav`, bảng với các cột `Tên`, `Mô tả`, `Giá` (`formatVnd`), `Đã bán`, `Trạng thái` (`Đang bán`/`Đang ẩn`), cột thao tác; phân trang; có trạng thái đang tải, lỗi kèm thử lại, và rỗng `Chưa có combo nào` (TC-46).
- [x] Form trên đầu trang có các ô `Tên`*, `Mô tả`, `Giá (VND)`*, `Ảnh (URL https)`, nút `Thêm combo`.
  - Bấm `Sửa` ở một dòng: điền form, nút đổi thành `Lưu thay đổi`, có thêm `Hủy`.
  - Lưu gọi `POST /api/admin/combos` hoặc `PUT /api/admin/combos/{id}`.
  - Thành công: xóa form, invalidate `['admin-combos']` và `['combos']`.
  - Lỗi field server (`name`, `priceVnd`, `imageUrl`) hiện dưới ô; dữ liệu đã nhập giữ nguyên; nút bị khóa khi đang gửi (TC-46).
- [x] `Ẩn`/`Hiện` gọi `PUT /api/admin/combos/{id}/visibility`. `Xóa` hỏi `window.confirm`; lỗi 409 hiện `errorMessage` (thông điệp `RESOURCE_IN_USE`) (TC-46).

## Wiring
- Adds: `AdminCombosPage`. Called from: `App.tsx` và `AdminNav`.

## Context
- Client chỉ kiểm ô bắt buộc (`Bắt buộc`); giá và URL do server kiểm.
- Không hiển thị ảnh trên trang admin. Chỉ hiện URL dạng chữ nếu có.

## Pattern to mirror
`web/src/pages/AdminMoviesPage.tsx` (task-204) cho bảng, ẩn, xóa, phân trang. `AdminShowtimePage.tsx` cho lỗi field.

## Constraints / Do NOT touch
- Không sửa `BookingPage` hay `BookingDto` (task-209).

## Self-check
- In `.`: `npm --prefix web run typecheck`
- In `.`: `npm --prefix web run lint`
- In `.`: `npm --prefix web run test -- src/pages/AdminCombosPage.test.tsx`
