---
id: task-206
title: "Combos: entities, migration, seed, admin and public API"
group: 2
depends_on: []
files:
  - src/Domain/Entities/Combo.cs   # new
  - src/Domain/Entities/BookingCombo.cs   # new
  - src/Domain/Entities/Booking.cs
  - src/Infrastructure/Persistence/Configurations/ComboConfiguration.cs   # new
  - src/Infrastructure/Persistence/Configurations/BookingComboConfiguration.cs   # new
  - src/Infrastructure/Persistence/AppDbContext.cs
  - src/Application/Abstractions/IAppDbContext.cs
  - src/Infrastructure/Persistence/Migrations/<timestamp>_AddCombos.cs   # new
  - src/Infrastructure/Persistence/Migrations/<timestamp>_AddCombos.Designer.cs   # new
  - src/Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs
  - src/Infrastructure/Persistence/DbSeeder.cs
  - src/Application/Combos/ComboDtos.cs   # new
  - src/Application/Combos/IComboQueries.cs   # new
  - src/Application/Combos/ComboQueries.cs   # new
  - src/Application/Admin/AdminComboDtos.cs   # new
  - src/Application/Admin/IAdminComboService.cs   # new
  - src/Application/Admin/AdminComboService.cs   # new
  - src/Api/Controllers/CombosController.cs   # new
  - src/Api/Controllers/AdminCombosController.cs   # new
  - tests/Tests/Admin/AdminComboTests.cs   # new
  - tests/Tests/Api/CombosEndpointsTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: todo
---

## Objective
Thêm combo bắp nước: hai bảng `Combo` và `BookingCombo`, seed 3 combo, API admin (`api/admin/combos`) và API công khai
`GET /api/combos`.

## Definition of Done
- [ ] Entity, cấu hình, `DbSet<Combo> Combos`, `DbSet<BookingCombo> BookingCombos` và `Booking.Combos` đúng § Shared names. Migration `AddCombos` chỉ tạo hai bảng mới.
- [ ] Seed: nếu `Combos` rỗng thì thêm 3 combo, tách khỏi điều kiện `Movies.Any`:
  - `Combo Solo`: "1 bắp ngọt vừa + 1 nước ngọt vừa", 79 000;
  - `Combo Couple`: "1 bắp ngọt lớn + 2 nước ngọt vừa", 109 000;
  - `Combo Family`: "2 bắp ngọt lớn + 4 nước ngọt vừa", 189 000.
  Mảng seed là `public static` để test so sánh.
- [ ] `GET /api/combos` (ẩn danh) chỉ trả combo đang bán, sắp `PriceVnd` rồi `Id`, tối đa 50 (TC-33).
- [ ] Admin: các endpoint đúng bảng "Admin: combo" trong SYSTEM-CONTEXT.md; khách nhận 403 (TC-37).
- [ ] Tạo trả 201; sửa giá trả 200 (TC-34).
- [ ] Lỗi 400 (TC-35):
  - tên trùng: field `name`, "A combo with this name already exists.";
  - giá ngoài 1 000..5 000 000: field `priceVnd`;
  - `imageUrl` không phải URL tuyệt đối `https`: field `imageUrl`.
- [ ] `DELETE` combo chưa bán trả 204; đã bán trả 409 `RESOURCE_IN_USE`. Combo bị ẩn mất khỏi `/api/combos` (TC-36).

## Wiring
- Adds: `CombosController` (`[Route("api/combos")]`, không `[Authorize]`), `AdminCombosController` (`[Route("api/admin/combos")]`, policy Admin), `ComboQueries`, `AdminComboService` (cài `IApplicationService`).
- Called from: HTTP; web ở task-208 và task-209; thanh toán ở task-207 đọc bảng `Combos`.

## Context
- `ComboConfiguration`: `Name` max 100 + unique index; `Description` max 500; `ImageUrl` max 500; `IsActive` có C# default `true`, không gọi `HasDefaultValue` (bảng mới, không có dòng cũ).
- `BookingComboConfiguration`: `HasKey(x => new { x.BookingId, x.ComboId })`, `HasIndex(x => x.ComboId)`. Hai FK tới `Booking` (qua `Booking.Combos`) và `Combo` đều `OnDelete(DeleteBehavior.Restrict)`.
- Trim `Name`, `Description`, `ImageUrl`. `Name` rỗng sau trim thì lỗi field `name`. Chuỗi không bắt buộc rỗng thì lưu `null`.
- `ImageUrl` hợp lệ khi `Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps` (WEB-1).
- Tên trùng: để unique index quyết định (BE-17). Bắt `DbUpdateException` khi `IsUniqueViolation(ex)` và đổi thành lỗi field `name`. Cùng cách với email ở `src/Application/Auth/AuthService.cs`.
- Thời gian: `CreatedAt`, `UpdatedAt` lấy từ `TimeProvider`.
- `SoldQuantity = c.BookingCombos.Sum(...)`: không có navigation ngược thì dùng `db.BookingCombos.Where(x => x.ComboId == c.Id).Sum(x => (int?)x.Quantity) ?? 0`, tính trong `Select`.
- Xóa: `ExecuteDeleteAsync` với điều kiện `c.Id == id && !db.BookingCombos.Any(x => x.ComboId == id)`.
  - 0 dòng: phân biệt bằng truy vấn tồn tại; không tồn tại thì 404, còn lại thì 409.
  - Bắt vi phạm FK và đổi thành 409, phòng trường hợp combo được bán chen giữa.
- Visibility: `ExecuteUpdateAsync` cập nhật `IsActive` và `UpdatedAt`; 0 dòng thì 404.

## Pattern to mirror
- `src/Application/Movies/MovieQueries.cs` + `src/Api/Controllers/MoviesController.cs` cho API công khai.
- task-202 (`AdminMoviesController`, `AdminMovieService`) cho API admin và `VisibilityRequest`.
- `src/Infrastructure/Persistence/Configurations/MovieCastMemberConfiguration.cs` cho cấu hình.

## Constraints / Do NOT touch
- Không sửa thanh toán (task-207). Không sửa migration cũ.
- Test đếm combo seed so với mảng seed, không viết cứng số 3.

## Self-check
- In `.`: `dotnet build --nologo`
- In `.`: `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
- In `.`: `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Admin.AdminComboTests|FullyQualifiedName~CinemaBooking.Tests.Api.CombosEndpointsTests|FullyQualifiedName~CinemaBooking.Tests.Persistence"`
