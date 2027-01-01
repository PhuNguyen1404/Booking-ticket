# Bảo mật

## Bí mật
- Bí mật chỉ đi qua user-secrets (dự án `src/Api`) hoặc biến môi trường. Không ghi vào `appsettings*.json` hay code.
- Khóa cần có: `Jwt:SigningKey` (tối thiểu 32 byte), `Seed:AdminPassword`, connection string SQL Server.
- `MSSQL_SA_PASSWORD` nằm trong `.env`, file này bị gitignore; chỉ commit `.env.example`.
- Thiếu bí mật thì cấu hình validate lúc khởi động và dừng, nêu đúng tên khóa.

## Xác thực
- Mật khẩu băm bằng `PasswordHasher<User>`; độ dài 8–128 ký tự.
- Email tối đa 256 ký tự, chuẩn hóa bằng `Trim().ToLowerInvariant()`; email trùng do unique index quyết định.
- JWT HS256, hết hạn sau 60 phút, kiểm đủ chữ ký, thuật toán, hạn, issuer và audience, clock skew 30 giây.
- Token gửi qua cookie `cb_access` (HttpOnly, Secure, SameSite=Strict, Path=`/api`) hoặc header `Authorization: Bearer`.
- Không thu hồi token trước hạn: đây là rủi ro đã chấp nhận, lifetime ngắn để giảm thiểu.
- Đăng nhập sai email và sai mật khẩu trả cùng `INVALID_CREDENTIALS`; khi không có user vẫn verify một hash giả để thời gian gần như nhau.
- Rate limit login và register theo IP (`RateLimiting:AuthPermitPerMinute`, mặc định 10 mỗi phút).

## Phân quyền
- Mọi endpoint booking lọc theo `UserId` của người gọi ngay trong query; booking của người khác trả 404.
- Endpoint admin dùng policy `Admin`.
- Request dùng DTO riêng, không bind entity. Response không chứa `PasswordHash` hay `BookingId` của ghế.

## Log
- Không ghi password, token, email đầy đủ. Dùng userId để định danh.

## Web
- Không dùng `dangerouslySetInnerHTML`.
- Redirect sau đăng nhập chỉ nhận đường dẫn nội bộ bắt đầu bằng một `/`, không phải `//` hoặc `/\`.
- Web không lưu token trong storage; phiên được xác định qua `/api/auth/me`.
