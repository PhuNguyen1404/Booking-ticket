# Tài liệu

Mục lục của `docs/`. Mỗi dòng là một file.

- `getting-started.md`: cài đặt và chạy API, web, test; dùng SQL Server.
- `product-specs/requirements.md`: yêu cầu sản phẩm (tiếng Anh) và phạm vi.
- `design-docs/erd.md`: sơ đồ quan hệ các bảng, và giải thích từng quan hệ.
- `design-docs/booking-states.md`: sơ đồ trạng thái booking (`Pending → Paid / Expired / Cancelled`) và hoàn tiền.
- `design-docs/seat-hold.md`: lý do và cách giữ ghế không bị trùng.
- `RELIABILITY.md`: dạng lỗi, hành vi khi lỗi, retry, sweeper, hạn chế đã biết.
- `SECURITY.md`: bí mật, xác thực, phân quyền, quy tắc log và web.

Quy ước: mỗi sự thật chỉ nằm ở một file. Quyết định mới được ghi ngay trong session đưa ra quyết định.
