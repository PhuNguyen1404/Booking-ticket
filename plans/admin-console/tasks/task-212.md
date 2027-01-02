---
id: task-212
title: Update requirements, ERD and architecture docs
group: 3
depends_on: []
files:
  - docs/product-specs/requirements.md
  - docs/design-docs/erd.md
  - docs/design-docs/booking-states.md
  - ARCHITECTURE.md
model: haiku
risk: low
ui_verify: none
status: done
---

## Objective
Tài liệu mô tả đúng khu admin mới, cơ chế ẩn, combo và dashboard, để người và agent sau không đọc phải thông tin cũ.

## Definition of Done
- [x] `requirements.md` thêm các requirement mới, đánh số tiếp theo số lớn nhất hiện có, cùng văn phong tiếng Anh như R10:
  - admin quản lý phim: tạo, sửa, ẩn; xóa bị chặn với `RESOURCE_IN_USE` khi có booking; đổi thời lượng bị chặn khi có suất;
  - admin sửa và xóa suất chỉ khi chưa có booking; ẩn suất;
  - phim hoặc suất ẩn không hiện với khách và không giữ ghế được (`SHOWTIME_CLOSED`); booking đã có vẫn dùng được;
  - combo: admin quản lý; khách chọn khi thanh toán, tối đa 10 loại × 10 phần; giá chốt lúc thanh toán; `COMBO_UNAVAILABLE`; hoàn tiền gồm combo;
  - dashboard: vé và doanh thu theo phim, booking Paid theo `PaidAt`, mặc định 30 ngày, tối đa 366 ngày.
- [x] `erd.md` thêm `Movie.IsActive`, `Showtime.IsActive`, bảng `Combo`, `BookingCombo` với khóa và quan hệ, theo cú pháp sơ đồ hiện có trong file.
- [x] `booking-states.md` ghi rằng số tiền thu khi thanh toán = tiền ghế + combo, và `TotalVnd` được cập nhật trong commit chuyển sang Paid.
- [x] `ARCHITECTURE.md`, § Domain map:
  - Catalog thêm cờ ẩn và các entry point `/api/admin/movies`, `/api/admin/showtimes`, `/api/admin/dashboard`;
  - thêm dòng domain `Combo` (`/api/combos`, `/api/admin/combos`);
  - Web nhắc khu `/admin`.
  § Cross-cutting, dòng Lỗi: thêm `RESOURCE_IN_USE` cho thao tác bị chặn vì đã có booking.

## Context
- Sự thật nằm ở SYSTEM-CONTEXT.md § Contracts touched và PLAN.md § Notes. Chỉ ghi điều đã có trong đó, không thêm hành vi mới.
- Giữ văn phong và ngôn ngữ của từng file (requirements viết tiếng Anh, ARCHITECTURE viết tiếng Việt).

## Constraints / Do NOT touch
- Không sửa code, không sửa tài liệu khác.

## Self-check
- In `.`: `git diff --stat -- docs ARCHITECTURE.md`
