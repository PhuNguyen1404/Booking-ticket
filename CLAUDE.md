# Cinema Booking: hướng dẫn cho agent

Hệ thống đặt vé xem phim: ASP.NET Core Web API (.NET 10), EF Core, SQL Server (dev/test dùng SQLite), web React + Vite trong `web/`.

## Start here
- Đọc `ARCHITECTURE.md` trước khi sửa code: bản đồ domain, tầng, luật phụ thuộc.
- Tài liệu sản phẩm và thiết kế: `docs/README.md` (mục lục của `docs/`).
- Plan đang chạy: `plans/<slug>/`, mỗi tính năng một thư mục (hiện có `plans/cinema-booking/`).

## Commands
Chạy ở gốc repo.
- `./init.ps1`: đường chuẩn (restore, build, test, và web nếu có `web/package.json`). `-DryRun` chỉ in các bước.
- `dotnet build --nologo` · `dotnet test --nologo` · `dotnet format --verify-no-changes`
- Một lớp test: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.<Folder>.<Class>"`
- Migration mới: `dotnet tool run dotnet-ef migrations add <Name> --project src/Infrastructure --startup-project src/Infrastructure --output-dir Persistence/Migrations`
- Kiểm migration khớp model: `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
- Chạy API: `dotnet run --project src/Api` (http://localhost:5080)
- Web, trong `web/` (tạo ở task-011): `npm run dev|typecheck|lint|test|build`

## Hard rules
- Giờ hiện tại chỉ lấy qua `TimeProvider` được inject; không `DateTime.Now/UtcNow` trong `src/`.
- Đổi trạng thái ghế/booking/payment bằng `ExecuteUpdateAsync` có điều kiện + đếm số dòng (`docs/design-docs/seat-hold.md`).
- Lỗi API là ProblemDetails với `code` thuộc `src/Application/Common/ErrorCodes.cs`; không lộ message hay stack.
- Không gọi cổng thanh toán trong transaction.
- Không có bí mật trong repo: dùng user-secrets hoặc biến môi trường.
- Không sửa migration đã tạo; đổi model thì tạo migration mới.
- Không đánh dấu xong khi chưa chạy kiểm chứng.

## Working with plans
- Tính năng lớn đi qua feature-workflow; plan nằm ở `plans/<slug>/`, xem trạng thái bằng `fw show plans/<slug>`.
- Không sửa tay bảng Tasks trong plan.
- Bài học dùng lại được ghi vào `plans/LESSONS.md` (file được tạo khi có bài học đầu tiên).

## End of session
- `./init.ps1` vẫn xanh.
- Tiến độ đã ghi trong plan; rủi ro còn lại đã ghi.
- Không để thay đổi dở mà không ghi lại.

## Feature-workflow host contract
- Mode: single-repo
- Host root: . (thư mục chứa file này)
- Plans root: plans/
- Code paths relative to: repo root
- Write guard: none
- After merge: none
- Review standards: auto
- Language: Tiếng Việt (code, identifiers, code comments: English)
