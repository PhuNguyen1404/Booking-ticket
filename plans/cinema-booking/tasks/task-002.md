---
id: task-002
title: Write requirements, ERD and booking state diagram
group: 1
depends_on: []
files:
  - docs/product-specs/requirements.md   # new
  - docs/design-docs/erd.md   # new
  - docs/design-docs/booking-states.md   # new
model: haiku
risk: low
ui_verify: none
status: done
---

## Objective
Viết tài liệu tuần 1: yêu cầu hệ thống bằng tiếng Anh, ERD của schema trong SYSTEM-CONTEXT.md và sơ đồ trạng thái booking.

## Definition of Done
- [x] `docs/product-specs/requirements.md` có đúng 10 yêu cầu tiếng Anh đánh số `R1`…`R10`, mỗi yêu cầu một câu kiểm chứng được.
- [x] `docs/design-docs/erd.md` có một khối ```` ```mermaid ```` `erDiagram` với đủ 9 bảng, khóa chính/ngoại, và một mục giải thích
      (tiếng Việt) cho từng quan hệ.
- [x] `docs/design-docs/booking-states.md` có `stateDiagram-v2` với `Pending`, `Paid`, `Expired`, `Cancelled` và bảng chuyển trạng thái.
- [x] Mọi con số (10 phút, 8 ghế, 30 phút, +20 000 ₫, 14 ngày) khớp SYSTEM-CONTEXT.md và PLAN.md § Notes.

## Wiring
- Adds: ba tài liệu Markdown. Không có call site (tài liệu, không phải code); `README.md` do task-001 viết, không link tới đây để tránh hai task cùng sửa một file.

## Context
Nguồn sự thật: SYSTEM-CONTEXT.md § Contracts, § Schema, § Auth và PLAN.md § Notes. Không phát minh hành vi mới.

`requirements.md` — 10 yêu cầu, gợi ý nội dung (viết lại thành câu tiếng Anh hoàn chỉnh):
R1 đăng ký bằng email duy nhất (không phân biệt hoa thường) và mật khẩu 8–128 ký tự; R2 đăng nhập nhận JWT 60 phút;
R3 khách xem phim và suất chiếu trong 14 ngày tới; R4 khách xem sơ đồ ghế với trạng thái Available/Held/Booked;
R5 người dùng giữ tối đa 8 ghế của một suất trong 10 phút (ví dụ của spec: *"A user can hold up to 8 seats for 10 minutes."*);
R6 không hai booking nào cùng giữ một ghế — yêu cầu thua nhận 409; R7 thanh toán chỉ thành công khi mọi ghế vẫn thuộc
booking và chưa hết hạn; R8 hủy booking Pending bất kỳ lúc nào, hủy vé Paid tới 30 phút trước giờ chiếu với hoàn tiền
toàn bộ; R9 booking Pending quá hạn thành Expired và ghế được nhả; R10 chỉ Admin tạo suất chiếu, không chồng giờ trong
cùng phòng (gồm 15 phút dọn phòng), ghế của suất được sinh sẵn với giá Vip = giá gốc + 20 000 VND.

`erd.md` — quan hệ cần giải thích: Users 1–n Bookings; Movies 1–n Showtimes; Auditoriums 1–n Seats; Auditoriums 1–n
Showtimes; Showtimes 1–n ShowtimeSeats; Seats 1–n ShowtimeSeats (ShowtimeSeats là bảng nối có trạng thái, PK kép);
Bookings 0..1–n ShowtimeSeats (ghế đang giữ/đã bán trỏ về booking, null khi trống); Bookings 1–n BookingSeats (lịch sử,
không đổi khi ghế bị giữ lại); Seats 1–n BookingSeats; Bookings 1–n Payments. Nêu lý do có cả ShowtimeSeats và BookingSeats.

`booking-states.md` — chuyển trạng thái (bảng: từ, sang, kích hoạt bởi, điều kiện):
`[*] → Pending` (POST /api/bookings) · `Pending → Paid` (pay; ghế còn thuộc booking và chưa hết hạn) · `Pending → Expired`
(hết 10 phút: sweeper, hoặc hiển thị hiệu lực khi đọc) · `Pending → Cancelled` (cancel) · `Paid → Cancelled` (cancel ≥ 30 phút
trước giờ chiếu, hoàn tiền) · `Paid`, `Expired`, `Cancelled` là trạng thái cuối (trừ Paid → Cancelled). Thêm một dòng về
trạng thái ghế: `Available → Held → Booked`, `Held → Available` (hủy/hết hạn), `Booked → Available` (hủy vé Paid).

## Constraints / Do NOT touch
- Chỉ ba file trên. Mục lục `docs/README.md` do task-015 viết. Không đổi code, không đổi SYSTEM-CONTEXT.md.

## Self-check
- Ở gốc repo: `grep -c "^- \*\*R[0-9]" docs/product-specs/requirements.md` (hoặc định dạng bạn chọn) cho ra 10; mở ba file kiểm khối mermaid đóng đủ.
