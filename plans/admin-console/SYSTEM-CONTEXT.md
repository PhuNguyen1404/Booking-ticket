# System Context: Admin console

## Affected modules
| Module | Role in this feature | Why |
| --- | --- | --- |
| `src/Domain` | `Movie.IsActive`, `Showtime.IsActive`, entity `Combo`, `BookingCombo` | ẩn thay cho xóa; combo mua kèm vé |
| `src/Infrastructure/Persistence` | cấu hình EF, 2 migration mới, seed combo, nhận diện lỗi khóa ngoại | model đổi |
| `src/Application` | `Admin/*` (phim, suất, combo, dashboard), `Combos/*`, lọc ẩn ở truy vấn công khai, thanh toán kèm combo | nghiệp vụ |
| `src/Api/Controllers` | controller admin mới + `CombosController` công khai | endpoint |
| `web/src` | các trang `/admin/*`, `AdminNav`, chọn combo ở `BookingPage` | giao diện |

## Contracts touched
Mọi endpoint `/api/admin/*` có `[Authorize(Policy = AuthPolicies.Admin)]` ở cấp controller. Chưa đăng nhập trả 401, không phải admin trả 403.
Danh sách có phân trang dùng `Paging.Normalize(page, pageSize)` (mặc định 20, tối đa 50) và trả `PagedResult<T>`.

**Mã lỗi mới** (`ErrorCodes`, `ErrorStatusMap`, `web/src/lib/errorMessages.ts`):
- `RESOURCE_IN_USE`: 409, không retryable. Web hiển thị: `Dữ liệu đã có người đặt vé nên không thể thay đổi hoặc xóa. Hãy ẩn thay vì xóa.`
- `COMBO_UNAVAILABLE`: 409, không retryable. Web hiển thị: `Combo đã thay đổi hoặc ngừng bán, vui lòng chọn lại.`

**Ẩn (visibility)**: một suất là công khai khi `showtime.IsActive && showtime.Movie.IsActive`.
- `GET /api/movies` chỉ trả phim `IsActive`. `GET /api/movies/{id}` và `GET /api/movies/{id}/showtimes` của phim ẩn trả 404 `NOT_FOUND`.
- `GET /api/movies/{id}/showtimes` chỉ trả suất `IsActive`. `GET /api/showtimes/{id}/seats` của suất không công khai trả 404.
- `POST /api/bookings` trên suất không công khai trả 409 `SHOWTIME_CLOSED`.
- Booking đã có vẫn xem, thanh toán và hủy được như cũ.

**Admin: phim** (`AdminMoviesController`, route `api/admin/movies`)
| Method, path | Body | Thành công | Lỗi |
| --- | --- | --- | --- |
| `GET ?page&pageSize` | | 200 `PagedResult<AdminMovieListItemDto>`, sắp theo `Title`, rồi `Id` | 400 paging |
| `GET /{id}` | | 200 `AdminMovieDetailDto` | 404 |
| `POST` | `SaveMovieRequest` | 201 `AdminMovieDetailDto`, `IsActive = true` | 400 |
| `PUT /{id}` | `SaveMovieRequest` | 200 `AdminMovieDetailDto` | 400, 404, 409 `RESOURCE_IN_USE` khi đổi `DurationMinutes` mà phim đã có suất chiếu nào |
| `PUT /{id}/visibility` | `VisibilityRequest` | 204 | 400, 404 |
| `DELETE /{id}` | | 204: xóa cast, ghế của suất, suất, phim | 404, 409 `RESOURCE_IN_USE` khi bất kỳ suất nào của phim có booking (mọi trạng thái) |

**Admin: suất chiếu** (`AdminController`, route `api/admin`, thêm vào endpoint sẵn có)
| Method, path | Body | Thành công | Lỗi |
| --- | --- | --- | --- |
| `GET showtimes?movieId&page&pageSize` | | 200 `PagedResult<AdminShowtimeListItemDto>`, sắp `StartsAt` giảm dần, rồi `Id` giảm dần; kể cả suất ẩn | 400 paging |
| `PUT showtimes/{id}` | `CreateShowtimeRequest` (dùng lại) | 200 `AdminShowtimeDto`; ghế được sinh lại theo phòng và giá mới | 400, 404, 409 `RESOURCE_IN_USE` khi suất có booking, 409 `SHOWTIME_OVERLAP` (không tính chính nó) |
| `PUT showtimes/{id}/visibility` | `VisibilityRequest` | 204 | 400, 404 |
| `DELETE showtimes/{id}` | | 204 | 404, 409 `RESOURCE_IN_USE` |

**Admin: combo** (`AdminCombosController`, route `api/admin/combos`)
| Method, path | Body | Thành công | Lỗi |
| --- | --- | --- | --- |
| `GET ?page&pageSize` | | 200 `PagedResult<AdminComboDto>`, sắp `Name`, rồi `Id`; kể cả combo ẩn | 400 |
| `POST` | `SaveComboRequest` | 201 `AdminComboDto`, `IsActive = true` | 400 (tên trùng: field `name`) |
| `PUT /{id}` | `SaveComboRequest` | 200 `AdminComboDto` | 400, 404 |
| `PUT /{id}/visibility` | `VisibilityRequest` | 204 | 400, 404 |
| `DELETE /{id}` | | 204 | 404, 409 `RESOURCE_IN_USE` khi đã bán (có `BookingCombo`) |

**Công khai: combo**: `GET /api/combos` (ẩn danh được) trả 200 `IReadOnlyList<ComboDto>`, gồm combo `IsActive`, sắp theo `PriceVnd` rồi `Id`, tối đa 50.

**Thanh toán kèm combo**: `POST /api/bookings/{id}/pay` nhận thêm `combos` (không bắt buộc).
- `combos` có combo không tồn tại hoặc đang ẩn: 409 `COMBO_UNAVAILABLE`, không gọi cổng thanh toán.
- `comboId` trùng: 400, field `combos`.
- Số tiền thu = `Booking.TotalVnd` hiện tại (tiền ghế khi còn Pending) + Σ `quantity × PriceVnd`.
- Khi commit: `TotalVnd` = số tiền thu, lưu các dòng `BookingCombo` với giá chốt tại lúc thu.
- Gọi lại với booking đã Paid thì trả booking như cũ, bỏ qua `combos`.
- `BookingDto` có thêm `Combos` ở cuối record.

**Dashboard**: `GET /api/admin/dashboard/movie-sales?from&to` (`AdminDashboardController`, route `api/admin/dashboard`) trả 200 `MovieSalesReportDto`.
- `from`, `to` là `DateTimeOffset` và không bắt buộc. Mặc định `to` = bây giờ (`TimeProvider`), `from` = `to` − 30 ngày.
- Lỗi 400: `from >= to` (field `from`); `to − from > 366 ngày` (field `to`).
- Chỉ đếm booking `Status == Paid` có `PaidAt` trong `[from, to)`.

## Shared names (import these, never declare them again)
| name | kind and exact shape | file | written by |
| --- | --- | --- | --- |
| `ErrorCodes.ResourceInUse` | `const string = "RESOURCE_IN_USE"` | `src/Application/Common/ErrorCodes.cs` | task-201 |
| `ErrorCodes.ComboUnavailable` | `const string = "COMBO_UNAVAILABLE"` | same | task-207 |
| `Movie.IsActive`, `Showtime.IsActive` | `bool`, default `true` (migration `defaultValue: true`) | `src/Domain/Entities/*.cs` | task-201 |
| `IDbErrorClassifier.IsForeignKeyViolation` | `bool IsForeignKeyViolation(Exception ex)`: SQL Server `Number 547`; SQLite `SqliteErrorCode 19` với `SqliteExtendedErrorCode 787`, hoặc `1811` khi message chứa "FOREIGN KEY constraint failed" (FK `Restrict` của EF trên SQLite báo 1811) | `src/Application/Abstractions/IDbErrorClassifier.cs` | task-201 |
| `VisibilityRequest` | `public sealed record VisibilityRequest([Required] bool? IsActive);` | `src/Application/Admin/AdminDtos.cs` | task-201 |
| `AdminMovieListItemDto` | `(int Id, string Title, string Genre, int DurationMinutes, string AgeRating, int? ReleaseYear, bool IsActive, int ShowtimeCount, int BookingCount)` | `src/Application/Admin/AdminMovieDtos.cs` | task-202 |
| `AdminMovieDetailDto` | `(int Id, string Title, string? OriginalTitle, int? ReleaseYear, string? Director, decimal? ImdbRating, string Genre, int DurationMinutes, string AgeRating, bool IsActive, MovieDescriptionDto? Description, IReadOnlyList<AdminCastMemberDto> Cast, int ShowtimeCount, int BookingCount)` | same | task-202 |
| `AdminCastMemberDto` | `(string ActorName, string CharacterName, string CharacterDescription)`, sắp theo `BillingOrder` | same | task-202 |
| `SaveMovieRequest`, `SaveMovieDescription`, `SaveCastMember` | xem task-202 | same | task-202 |
| `AdminShowtimeListItemDto` | `(int Id, int MovieId, string MovieTitle, int AuditoriumId, string AuditoriumName, DateTime StartsAt, DateTime EndsAt, long BasePriceVnd, bool IsActive, bool MovieIsActive, int BookingCount, int SoldSeatCount)`; `SoldSeatCount` = số `BookingSeat` của booking Paid | `src/Application/Admin/AdminDtos.cs` | task-203 |
| `Combo` | `int Id; required string Name (max 100, unique); string? Description (max 500); long PriceVnd; string? ImageUrl (max 500); bool IsActive; DateTime CreatedAt; DateTime UpdatedAt` | `src/Domain/Entities/Combo.cs` | task-206 |
| `BookingCombo` | `Guid BookingId; int ComboId; int Quantity; long UnitPriceVnd; Booking Booking; Combo Combo`; PK `(BookingId, ComboId)`, FK Restrict; `Booking.Combos` collection | `src/Domain/Entities/BookingCombo.cs` | task-206 |
| `ComboDto` | `(int Id, string Name, string? Description, long PriceVnd, string? ImageUrl)` | `src/Application/Combos/ComboDtos.cs` | task-206 |
| `AdminComboDto` | `(int Id, string Name, string? Description, long PriceVnd, string? ImageUrl, bool IsActive, int SoldQuantity)` | `src/Application/Admin/AdminComboDtos.cs` | task-206 |
| `SaveComboRequest` | `([Required][StringLength(100, MinimumLength = 1)] string Name, [StringLength(500)] string? Description, [Range(1_000d, 5_000_000d)] long PriceVnd, [StringLength(500)] string? ImageUrl)` | same | task-206 |
| `ComboLineRequest` | `([Required] int? ComboId, [Range(1, 10)] int Quantity)` | `src/Application/Bookings/PayBookingRequest.cs` | task-207 |
| `BookingComboDto` | `(int ComboId, string Name, int Quantity, long UnitPriceVnd)`; `BookingDto.Combos` sắp theo `Name` | `src/Application/Bookings/BookingDtos.cs` | task-207 |
| `MovieSalesReportDto` | `(DateTime From, DateTime To, MovieSalesTotalsDto Totals, IReadOnlyList<MovieSalesDto> Movies)` | `src/Application/Admin/AdminDashboardDtos.cs` | task-210 |
| `MovieSalesTotalsDto` | `(int Tickets, int Bookings, long TicketRevenueVnd, long ComboRevenueVnd)` | same | task-210 |
| `MovieSalesDto` | `(int MovieId, string Title, bool IsActive, int Tickets, int Bookings, long TicketRevenueVnd, long ComboRevenueVnd)` | same | task-210 |
| `AdminNav` | `export function AdminNav()`: thanh link con của khu admin | `web/src/components/AdminNav.tsx` | task-204 |

Bên web, JSON dùng camelCase. Type TypeScript nằm trong `web/src/api/types.ts`, tên giống DTO C# và field ở dạng camelCase. `DateTime` là `string` (ISO).

## Per repo: Booking ticket
- Admin hiện có: `src/Api/Controllers/AdminController.cs`, `src/Application/Admin/AdminShowtimeService.cs` (`CreateAsync` là mẫu cho transaction Serializable, execution strategy, overlap, sinh ghế bằng `ShowtimeRules.CreateSeats`).
- Service đăng ký tự động khi class cài `IApplicationService`; không sửa DI.
- Request DTO là `record`, attribute validation đặt ở tham số constructor (lesson). Field bắt buộc kiểu số dùng `int?` + `[Required]`.
- Lỗi nghiệp vụ: `throw new AppException(ErrorCodes.X, "English message.")`. Lỗi field: `FieldErrors = new Dictionary<string, string[]> { ["field"] = [..] }` với code `VALIDATION_FAILED`, tên field camelCase.
- Check-then-delete: kiểm tra trong transaction, và bắt thêm `DbUpdateException` có `IsForeignKeyViolation` rồi đổi thành `RESOURCE_IN_USE`. Các FK đều là `Restrict` nên DB chặn khi có booking chen vào giữa. Lỗi dự kiến được ném ra ngoài execution strategy, như `CreateAsync` đang làm.
- Đọc dữ liệu: `AsNoTracking()` + `Select` ra DTO; đếm và tổng tính trong SQL, không nạp cả bảng.
- Web: dữ liệu qua `@tanstack/react-query` và `apiFetch` (`web/src/api/client.ts`, 204 trả `undefined`). Lỗi hiển thị bằng `errorMessage(err)`, trạng thái tải và lỗi bằng `Loading` và `ErrorState` (`web/src/components/QueryState.tsx`). Lỗi field của server nằm ở `ApiError.fieldErrors`. Mẫu form: `web/src/pages/AdminShowtimePage.tsx`. Tiền: `formatVnd`, giờ: `formatDateTime` (`web/src/lib/format.ts`). Test trang: `web/src/test/renderPage.tsx`.
- Query key web: công khai `['movies', page]`, `['movie', id]`, `['movie-showtimes', movieId]`, `['seats', showtimeId]`, `['booking', id]`, `['my-bookings', page]`, `['combos']`. Admin: `['admin-movies', page]`, `['admin-movie', id]`, `['admin-showtimes', movieId ?? null, page]`, `['admin-auditoriums']`, `['admin-combos', page]`, `['movie-sales', from, to]`. Sau mutation admin, invalidate key admin của nó và các key công khai bị ảnh hưởng (`['movies']`, `['movie']`, `['movie-showtimes']`, `['combos']` theo prefix).
- Thao tác phá hủy (xóa) trên web hỏi lại bằng `window.confirm`. Nút bị vô hiệu khi mutation đang chạy (C-10).
- Không thêm thư viện. Biểu đồ dashboard vẽ bằng CSS (thanh `div` có `width` theo %).
- Commands (ở gốc repo): một lớp test `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.<Folder>.<Class>"` · web một file `npm --prefix web run test -- <path>` · `npm --prefix web run typecheck` · `npm --prefix web run lint`.
- Migration: `dotnet tool run dotnet-ef migrations add <Name> --project src/Infrastructure --startup-project src/Infrastructure --output-dir Persistence/Migrations`.
- Chạy app: `dotnet run --project src/Api` (http://localhost:5080) và `npm --prefix web run dev` (http://localhost:5173). Admin seed cần `Seed:AdminEmail` và `Seed:AdminPassword` qua user-secrets.

## Review standards
- BE-1, WEB-10: mọi endpoint admin có policy `Admin` ở cấp controller. Ẩn link trên web không thay cho kiểm tra ở server.
- BE-3: request chỉ mang field được liệt kê. Giá combo lấy từ DB, không từ client. `IsActive` chỉ đổi qua `/visibility`.
- BE-14, BE-16, C-14: sửa hoặc xóa suất và phim kiểm tra "chưa có booking" trong transaction Serializable. Vi phạm FK được đổi thành `RESOURCE_IN_USE`.
- BE-17: tên combo trùng do unique index quyết định (`IsUniqueViolation`). Không kiểm trước rồi mới insert.
- BE-18: xóa luôn có điều kiện theo id; không có đường nào xóa rỗng điều kiện.
- BE-20, C-18: danh sách admin phân trang qua `Paging.Normalize`; số dòng cast, combo trong một lần thanh toán và số phim trong báo cáo đều có trần.
- BE-22, BE-19: dashboard `GroupBy` trong SQL; danh sách admin đếm bằng subquery trong `Select`, không truy vấn theo từng dòng.
- BE-15, BE-14: thanh toán kèm combo vẫn thu tiền ngoài transaction. Điều kiện commit kiểm `TotalVnd` chưa đổi.
- C-19: tiền là `long` VND, không dùng số thực.
- C-20: mặc định khoảng ngày của dashboard lấy từ `TimeProvider`. Web gửi mốc đầu và cuối ngày theo giờ trình duyệt, dạng ISO có offset.
- WEB-1: `imageUrl` của combo chỉ nhận URL tuyệt đối `https:` (server kiểm). Web chỉ đặt `src` khi bắt đầu bằng `https://`.
- WEB-15, WEB-16: mỗi trang admin có trạng thái đang tải, rỗng và lỗi kèm nút thử lại. Form không gửi hai lần, giữ dữ liệu đã nhập khi lỗi, hiện lỗi server ở đúng field.
- WEB-17: nút và ô nhập có nhãn; trạng thái "Đang ẩn" có chữ, không chỉ dùng màu.
- BE-25, C-23: `BookingDto` chỉ thêm field ở cuối; các field cũ giữ nguyên. Các chỗ tạo `BookingDto` trong code phải truyền đủ đối số.
- C-38: mỗi nhánh lỗi (403, 404, 409, 400) có test.

## Constraints / do-not-break
- Không sửa migration đã có. Mỗi group đổi model tạo một migration mới: `AddCatalogVisibility` (task-201), `AddCombos` (task-206).
- Test đếm số phim seed so với `TopMovies.All.Count`; test đếm combo seed so với mảng seed (lesson).
- Luồng giữ ghế, thanh toán, hủy, sweeper hiện có và các test của chúng phải còn xanh.
- Chấp nhận (I8): ẩn suất đúng lúc có người đang giữ ghế thì lần giữ ghế đó vẫn có thể thành công; ẩn là cờ mềm.
- `AdminShowtimeService.CreateAsync` giữ nguyên hành vi.
- Assumed, not proven: SQLite của EF Core bật `PRAGMA foreign_keys` nên xóa vi phạm FK sẽ lỗi. Test của task-201 xác nhận điều này.

## Lessons learned
- Mọi file văn bản LF và có dòng trống cuối. Thiếu thì gate `dotnet format` đỏ.
- Attribute validation trên request `record` đặt ở tham số constructor, không dùng target `property:`.
- Mọi lời gọi `IPaymentGateway` đi qua `PaymentGatewayCalls`.
- Id số trong query key của web luôn là `number` (parse bằng `parseId`); id Guid là string.
- `useAuth().status` phân biệt `anonymous` với `unknown`; lỗi mạng không phải là đã đăng xuất.
- Mọi testcase `commands` phải có file test nằm trong `files` của một task.
- Thêm mã lỗi mới thì thêm dòng tương ứng vào `ExpectedStatuses` trong `tests/Tests/Api/ErrorHandlingTests.cs`.
- Đổi seed làm đỏ test ở task khác nếu test viết cứng số lượng.
- Mọi dữ liệu mà bất biến dựa vào (thời lượng phim, phim hoặc combo còn tồn tại và đang bán) phải được đọc lại bên trong transaction ghi, không chỉ ở bước kiểm trước đó.
- Query dùng chung giữa nhiều trang (cùng query key) khai báo một lần trong `web/src/api/adminQueries.ts`.
