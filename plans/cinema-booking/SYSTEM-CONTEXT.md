# System Context — Cinema Booking

Hệ thống đặt vé xem phim: ASP.NET Core Web API (.NET 10) + EF Core + SQL Server, xUnit, frontend React (Vite).
Repo bắt đầu gần như trống (chỉ có README.md, .gitattributes). Mọi đường dẫn dưới đây tính từ gốc repo.

## Affected repos / modules
| Repo or module | Role in this feature | Why (contract/impact) |
| --- | --- | --- |
| `src/Domain` | Entity, enum, quy tắc thuần (giá, trạng thái hiệu lực) | Không tham chiếu project nào |
| `src/Application` | Use case (service), DTO, `IAppDbContext`, mã lỗi | Tham chiếu Domain + gói `Microsoft.EntityFrameworkCore.Relational` |
| `src/Infrastructure` | `AppDbContext`, cấu hình EF, migration, seeder, JWT, hasher, cổng thanh toán giả lập | Tham chiếu Application |
| `src/Api` | Controller, auth, xử lý lỗi, background sweeper, Program.cs | Tham chiếu Application + Infrastructure |
| `tests/Tests` | Unit + integration test (WebApplicationFactory + SQLite in-memory) | Tham chiếu Api, Application, Infrastructure |
| `web` | React + TypeScript (Vite), gọi API qua proxy `/api` | Tiêu thụ hợp đồng HTTP bên dưới |

Tên project/thư mục theo spec (`src/Domain/Domain.csproj`…), nhưng `RootNamespace` và `AssemblyName` là
`CinemaBooking.Domain`, `CinemaBooking.Application`, `CinemaBooking.Infrastructure`, `CinemaBooking.Api`,
`CinemaBooking.Tests`. Solution: `CinemaBooking.slnx` ở gốc repo.

## Contracts touched
JSON camelCase, enum dạng chuỗi (`JsonStringEnumConverter`), thời gian ISO-8601 UTC có `Z`, tiền là số nguyên VND (`long`).
Mọi lỗi là ProblemDetails (RFC 9457): `{ type, title, status, detail, code, retryable, traceId, errors? , ...extensions }`.

| Method & path | Auth | Request | 2xx response |
| --- | --- | --- | --- |
| POST `/api/auth/register` | anonymous, rate-limited | `{ email, password, fullName }` | 201 `UserDto` |
| POST `/api/auth/login` | anonymous, rate-limited | `{ email, password }` | 200 `{ accessToken, expiresAt, user: UserDto }` + cookie `cb_access` |
| POST `/api/auth/logout` | anonymous | — | 204, xóa cookie `cb_access` |
| GET `/api/auth/me` | user | — | 200 `UserDto` |
| GET `/api/movies?page=1&pageSize=20` | anonymous | — | 200 `Paged<MovieDto>` |
| GET `/api/movies/{id}/showtimes` | anonymous | — | 200 `ShowtimeDto[]` (sắp chiếu, trong 14 ngày, theo `startsAt`) |
| GET `/api/showtimes/{id}/seats` | anonymous | — | 200 `SeatMapDto` |
| POST `/api/bookings` | user | `{ showtimeId, seatIds: int[] }` | 201 `BookingDto` + `Location` |
| GET `/api/bookings/{id}` | user (chủ booking) | — | 200 `BookingDto` |
| GET `/api/bookings/mine?page&pageSize` | user | — | 200 `Paged<BookingSummaryDto>` |
| POST `/api/bookings/{id}/pay` | user (chủ) | `{ simulateOutcome?: "Success" \| "Declined" }` | 200 `BookingDto` |
| POST `/api/bookings/{id}/cancel` | user (chủ) | — | 200 `BookingDto` |
| GET `/api/admin/auditoriums` | Admin | — | 200 `{ id, name, seatCount }[]` |
| POST `/api/admin/showtimes` | Admin | `{ movieId, auditoriumId, startsAt, basePriceVnd }` | 201 `AdminShowtimeDto` |

DTO:
- `UserDto { id:int, email, fullName, role:"Customer"|"Admin" }`
- `Paged<T> { items:T[], page, pageSize, totalCount }` — mặc định pageSize 20, tối đa 50, page ≥ 1.
- `MovieDto { id, title, description|null, genre, durationMinutes, ageRating }` — sắp theo `title`, rồi `id`.
- `ShowtimeDto { id, movieId, auditoriumId, auditoriumName, startsAt, endsAt, basePriceVnd }`
- `SeatMapDto { showtimeId, movieTitle, auditoriumName, startsAt, seats: SeatDto[] }`,
  `SeatDto { seatId, row, number, type:"Standard"|"Vip", priceVnd, status:"Available"|"Held"|"Booked" }` — sắp theo row rồi number; KHÔNG có bookingId.
- `BookingDto { id:guid, showtimeId, movieTitle, auditoriumName, startsAt, status, expiresAt, totalVnd, createdAt, paidAt|null, cancelledAt|null, refundStatus:null|"Pending"|"Refunded", seats: { seatId,row,number,priceVnd }[] }`
- `BookingSummaryDto { id, movieTitle, startsAt, status, totalVnd, seatCount, createdAt }` — sắp `createdAt` giảm dần, rồi `id`.
- `AdminShowtimeDto { id, movieId, auditoriumId, startsAt, endsAt, basePriceVnd, seatCount }`
- `status` trong mọi DTO là **trạng thái hiệu lực** (`Booking.EffectiveStatus(now)`), không phải giá trị thô trong DB.

Mã lỗi (`ErrorCodes`, một danh sách duy nhất) → HTTP (`src/Api/Errors/ErrorStatusMap.cs`):
`VALIDATION_FAILED` 400 · `UNAUTHORIZED` 401 · `INVALID_CREDENTIALS` 401 · `FORBIDDEN` 403 · `NOT_FOUND` 404 ·
`EMAIL_TAKEN` 409 · `SEAT_UNAVAILABLE` 409 (retryable, extension `unavailableSeatIds: int[]`) · `SHOWTIME_CLOSED` 409 ·
`SHOWTIME_OVERLAP` 409 · `BOOKING_NOT_PENDING` 409 · `BOOKING_EXPIRED` 409 · `CANCEL_WINDOW_CLOSED` 409 ·
`PAYMENT_DECLINED` 402 · `PAYMENT_PROVIDER_ERROR` 502 (retryable) · `TOO_MANY_REQUESTS` 429 (retryable, header `Retry-After`) ·
`INTERNAL_ERROR` 500 (retryable, không lộ message/stack).

## Shared names (import these, never declare them again)
| name | kind and exact shape | file | written by |
| --- | --- | --- | --- |
| entities | `User, Movie, Auditorium, Seat, Showtime, ShowtimeSeat, Booking, BookingSeat, Payment` (xem § Schema) | `src/Domain/Entities/*.cs` | task-003 |
| enums | `UserRole{Customer,Admin}`, `SeatType{Standard,Vip}`, `SeatStatus{Available,Held,Booked}`, `BookingStatus{Pending,Paid,Expired,Cancelled}`, `PaymentStatus{Declined,Succeeded,RefundPending,Refunded}`, `PaymentOutcome{Success,Declined}` | `src/Domain/Enums/*.cs` | task-003 |
| `Booking.EffectiveStatus(DateTime utcNow)` | `Pending && ExpiresAt < utcNow` → `Expired`, còn lại = `Status` | `src/Domain/Entities/Booking.cs` | task-003 |
| `ShowtimeSeat.EffectiveStatus(DateTime utcNow)` | `Held && HeldUntil < utcNow` → `Available`, còn lại = `Status` | `src/Domain/Entities/ShowtimeSeat.cs` | task-003 |
| `PricingRules` | `const long VipSurchargeVnd = 20_000; static long PriceFor(SeatType, long basePriceVnd)` | `src/Domain/Rules/PricingRules.cs` | task-003 |
| `ShowtimeRules` | `const int CleaningMinutes = 15; static DateTime EndsAt(DateTime startsAt, int durationMinutes)`; `static List<ShowtimeSeat> CreateSeats(Showtime showtime, IEnumerable<Seat> seats)` — mỗi ghế `Available`, `PriceVnd = PricingRules.PriceFor(seat.Type, showtime.BasePriceVnd)`, gán navigation `Showtime`/`Seat` (dùng được khi Id chưa có); KHÔNG tự thêm vào `showtime.Seats` — người gọi `AddRange` danh sách trả về | `src/Domain/Rules/ShowtimeRules.cs` | task-003 |
| `IAppDbContext` | `DbSet<…>` cho 9 entity (tên số nhiều: `Users, Movies, Auditoriums, Seats, Showtimes, ShowtimeSeats, Bookings, BookingSeats, Payments`), `DatabaseFacade Database`, `ChangeTracker ChangeTracker`, `Task<int> SaveChangesAsync(CancellationToken ct = default)` | `src/Application/Abstractions/IAppDbContext.cs` | task-003 |
| `IApplicationService` | interface đánh dấu, rỗng; `AddApplication()` quét assembly Application và đăng ký **scoped** mọi class không abstract cài nó, theo chính class và mọi interface khác của nó | `src/Application/Common/IApplicationService.cs`, `src/Application/DependencyInjection.cs` | task-004 |
| `AppException` | `sealed class AppException(string code, string message) : Exception` + `IReadOnlyDictionary<string,string[]>? FieldErrors { get; init; }` + `IReadOnlyDictionary<string,object?>? Extensions { get; init; }` | `src/Application/Common/AppException.cs` | task-004 |
| `ErrorCodes` | `static class` với các hằng chuỗi ở § Contracts | `src/Application/Common/ErrorCodes.cs` | task-004 |
| `Paging` / `PagedResult<T>` | `record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)`; `static (int Page,int PageSize) Paging.Normalize(int? page, int? pageSize)` ném `AppException(VALIDATION_FAILED)` khi page<1 hoặc pageSize ∉ [1,50]; mặc định 1/20 | `src/Application/Common/Paging.cs` | task-004 |
| `BookingOptions` | section `Booking`: `HoldMinutes=10` [1..60], `MaxSeatsPerBooking=8` [1..20], `CancelCutoffMinutes=30` [0..1440], `ExpirySweepSeconds=60` [10..3600], `ExpirySweepEnabled=true`, `PaymentTimeoutSeconds=10` [1..60]; validate on start, thông báo lỗi nêu key đầy đủ (`Booking:HoldMinutes must be between 1 and 60.`) | `src/Application/Common/BookingOptions.cs` | task-004 |
| `AddInfrastructure(IServiceCollection, IConfiguration)` | đăng ký DbContext (provider theo `Database:Provider`), `IAppDbContext`, `TimeProvider.System` (TryAdd), seeder, các adapter | `src/Infrastructure/DependencyInjection.cs` | task-003 (G1), task-006 (G2), task-008 (G3) |
| `DatabaseInitializer.InitializeAsync(IServiceProvider, CancellationToken)` | migrate (SqlServer, nếu `Database:MigrateOnStartup`) hoặc `EnsureCreated` (Sqlite), rồi seed nếu `Seed:Enabled` | `src/Infrastructure/Persistence/DatabaseInitializer.cs` | task-003 |
| `IPasswordHasher` | `string Hash(string password); bool Verify(string hash, string password)` | `src/Application/Abstractions/IPasswordHasher.cs` | task-006 |
| `ITokenIssuer` | `(string Token, DateTime ExpiresAt) Issue(User user)` | `src/Application/Abstractions/ITokenIssuer.cs` | task-006 |
| `IDbErrorClassifier` | `bool IsUniqueViolation(Exception ex)` (SqlException 2601/2627, SqliteException code 19 trong inner) | `src/Application/Abstractions/IDbErrorClassifier.cs` | task-006 |
| `ClaimsPrincipalExtensions.GetUserId()` | `int` từ claim `sub`; thiếu/không parse được → ném `AppException(UNAUTHORIZED)` | `src/Api/Auth/ClaimsPrincipalExtensions.cs` | task-006 |
| `AuthPolicies.Admin` | `const string Admin = "Admin"` — policy yêu cầu role `Admin` | `src/Api/Auth/AuthPolicies.cs` | task-006 |
| `IPaymentGateway` | `Task<PaymentResult> ChargeAsync(Guid bookingId, long amountVnd, PaymentOutcome simulate, CancellationToken ct)`; `Task<PaymentResult> RefundAsync(string providerReference, long amountVnd, CancellationToken ct)`; `record PaymentResult(bool Succeeded, string? ProviderReference, string? FailureReason)` | `src/Application/Abstractions/IPaymentGateway.cs` | task-008 |
| test factory | `CinemaApiFactory : WebApplicationFactory<Program>` — SQLite in-memory riêng mỗi instance, `FakeTimeProvider Clock` (bắt đầu 2030-01-01T00:00Z), `Configure(Action<Dictionary<string,string?>> settings)` và `ConfigureServices(Action<IServiceCollection>)`, cả hai gọi trước lần `CreateClient()` đầu tiên; `ExecuteDbAsync(Func<AppDbContext,Task>)` / `ExecuteDbAsync<T>(Func<AppDbContext,Task<T>>)` chạy trong scope mới | `tests/Tests/Support/CinemaApiFactory.cs` | task-004 |
| `TestData` | `static Task<Showtime> CreateShowtimeAsync(CinemaApiFactory f, DateTime startsAt, int auditoriumId = 1, long basePriceVnd = 90_000)` — suất mới của phim seed đầu tiên, có đủ `ShowtimeSeats`; `static Task<int[]> SeatIdsAsync(CinemaApiFactory f, int showtimeId, SeatType type, int count)` | `tests/Tests/Support/TestData.cs` | task-004 |
| `BookingQueries` | `internal static Task<BookingDto?> GetDtoAsync(IAppDbContext db, Guid bookingId, int userId, DateTime utcNow, CancellationToken ct)` — một chỗ duy nhất dựng `BookingDto` (lọc theo `UserId`) | `src/Application/Bookings/BookingQueries.cs` | task-008 |
| `ScriptedPaymentGateway` | test double cài `IPaymentGateway`: `Func<Guid,long,PaymentOutcome,CancellationToken,Task<PaymentResult>>? OnCharge`, `Func<string,long,CancellationToken,Task<PaymentResult>>? OnRefund` (null → hành vi như `FakePaymentGateway`), `int ChargeCount`, `int RefundCount` (Interlocked); `static ScriptedPaymentGateway Install(CinemaApiFactory f)` thay `IPaymentGateway` bằng singleton này | `tests/Tests/Support/ScriptedPaymentGateway.cs` | task-008 |

### Web shared names (`web/src`, written by task-011)
| name | shape | file |
| --- | --- | --- |
| `apiFetch<T>(path, opts?: { method?: string; body?: unknown; signal?: AbortSignal }): Promise<T>` | JSON, `credentials: 'same-origin'`; 204 → `undefined`; lỗi → ném `ApiError`; timeout `REQUEST_TIMEOUT_MS` = 15 000 (gộp với `signal` của người gọi; người gọi hủy → ném lại lỗi hủy) | `api/client.ts` |
| `ApiError extends Error` | `code: string; status: number; retryable: boolean; fieldErrors: Record<string,string[]>; extensions: Record<string,unknown>`; mất mạng → `code 'NETWORK_ERROR'`, `status 0`, retryable; hết timeout → `code 'TIMEOUT'`, `status 0`, retryable; body không phải ProblemDetails → `code 'HTTP_ERROR'`, retryable khi status ≥ 500 | `api/client.ts` |
| `isNotFound(err: unknown): err is ApiError` | `ApiError` có `status` 404 | `api/client.ts` |
| `setUnauthorizedHandler(fn: () => void)` | client gọi khi nhận 401 từ mọi path trừ `/api/auth/login` và `/api/auth/me` | `api/client.ts` |
| DTO types | `UserDto, Paged<T>, MovieDto, ShowtimeDto, SeatDto, SeatMapDto, BookingDto, BookingSeatDto, BookingSummaryDto, AuditoriumDto, AdminShowtimeDto, BookingStatus, SeatStatus, SeatType` đúng § Contracts | `api/types.ts` |
| `useAuth()` | `{ user: UserDto \| null; status: 'loading' \| 'authenticated' \| 'anonymous' \| 'unknown'; sessionError: unknown; recheck(): void; login(email, password): Promise<void>; register(email, password, fullName): Promise<void>; logout(): Promise<void> }` — `'anonymous'` chỉ khi server trả lời (401 từ `/me`, hoặc sau logout); `/me` lỗi khác mà chưa có câu trả lời nào → `'unknown'` (`sessionError` là lỗi đó; không coi là đã đăng xuất); `['me']` lỗi được lấy lại khi một query khác thành công hoặc khi gọi `recheck()` | `auth/AuthContext.tsx` |
| `<RequireAuth role?: 'Admin'>` | chưa đăng nhập → `/login?returnTo=<path hiện tại>`; `status` `'unknown'` → `<ErrorState>` với **Thử lại** = `recheck`; sai role → `Bạn không có quyền truy cập` | `auth/RequireAuth.tsx` |
| `formatVnd(n)`, `formatDateTime(iso)`, `formatDate(iso)` (thứ + ngày, để nhóm theo ngày), `bookingStatusLabel(s)`, `refundStatusLabel(s)` | `Intl` `vi-VN`, múi giờ `Asia/Ho_Chi_Minh`; nhãn: Pending `Chờ thanh toán`, Paid `Đã thanh toán`, Expired `Đã hết hạn`, Cancelled `Đã hủy`; refund Pending `Đang hoàn tiền`, Refunded `Đã hoàn tiền` | `lib/format.ts` |
| `errorMessage(err: unknown): string` | câu tiếng Việt theo `code` (bảng trong task-011) | `lib/errorMessages.ts` |
| `parsePage(raw: string \| null): number` | `?page=` là số nguyên dương tối đa 7 chữ số, còn lại `1` | `lib/paging.ts` |
| `parseId(raw: string \| undefined): number \| null`, `isGuid(raw): raw is string` | id số trong route (1…2147483647, không số 0 đầu) / Guid; không hợp lệ → trang hiện NotFound, không gọi API | `lib/routeParams.ts` |
| `safeReturnTo(raw: string \| null): string` | chỉ nhận chuỗi bắt đầu bằng đúng một `/` (không `//`, không `/\`), còn lại `/` | `lib/returnTo.ts` |
| `<Loading />`, `<ErrorState error onRetry />`, `<NotFoundState />` | ErrorState: tiêu đề `Không tải được dữ liệu`, dòng `errorMessage(error)`, nút **Thử lại**; lỗi 404 → `<NotFoundState />` (`Không tìm thấy dữ liệu` + link **Phim**, không có **Thử lại**) | `components/QueryState.tsx` |
| Query keys | `['movies', page]`, `['movie-showtimes', movieId]`, `['seats', showtimeId]`, `['booking', bookingId]`, `['my-bookings', page]`, `['me']`, `['admin-auditoriums']`, `['admin-movies']` — id số (`page`, `movieId`, `showtimeId`) luôn là `number` (trang đọc route bằng `parseId`, nơi invalidate dùng id từ DTO); `bookingId` là chuỗi Guid. TanStack so khóa theo kiểu: `'5'` ≠ `5` | — |
| Routes | `/` MoviesPage · `/movies/:movieId` MovieShowtimesPage · `/showtimes/:showtimeId` SeatMapPage · `/bookings/:bookingId` BookingPage (RequireAuth) · `/me/bookings` MyBookingsPage (RequireAuth) · `/admin/showtimes/new` AdminShowtimePage (RequireAuth Admin) · `/login` · `/register` · `*` NotFound | `App.tsx` |

Mỗi trang là named export cùng tên file trong `web/src/pages/`; style riêng của trang/component dùng CSS module cạnh file
(`X.module.css`); `index.css` chỉ chứa token (biến CSS) và style nền, do task-011 sở hữu. Màu trong CSS module luôn qua token
(`--color-bg`, `--color-text`, `--color-primary`, `--color-danger`, `--color-muted`, `--color-surface-muted`, `--color-vip`), không viết cứng.
| `AuthHelper` | `Task<HttpClient> CreateCustomerClientAsync(CinemaApiFactory f, string? email = null)`; `Task<HttpClient> CreateAdminClientAsync(CinemaApiFactory f)` (Bearer) | `tests/Tests/Support/AuthHelper.cs` | task-006 |

### Schema (tất cả khóa ngoại `DeleteBehavior.Restrict`; thời gian là `DateTime` UTC)
- `Users`: `Id int`, `Email` (256, unique, lưu lower-case), `FullName` (100), `PasswordHash` (200), `Role` (string 20), `CreatedAt`.
- `Movies`: `Id int`, `Title` (200), `Description` (2000, null), `Genre` (50), `DurationMinutes int`, `AgeRating` (10), `CreatedAt`.
- `Auditoriums`: `Id int`, `Name` (50, unique), `CreatedAt`.
- `Seats`: `Id int`, `AuditoriumId`, `Row` (2), `Number int`, `Type` (string 20). Unique `(AuditoriumId, Row, Number)`.
- `Showtimes`: `Id int`, `MovieId`, `AuditoriumId`, `StartsAt`, `EndsAt`, `BasePriceVnd long`, `CreatedAt`. Index `(MovieId, StartsAt)`, `(AuditoriumId, StartsAt)`.
- `ShowtimeSeats`: PK `(ShowtimeId, SeatId)`, `PriceVnd long`, `Status` (string 20), `BookingId guid?` FK→Bookings, `HeldUntil DateTime?`. Index `BookingId`, `(Status, HeldUntil)`.
- `Bookings`: `Id guid`, `UserId`, `ShowtimeId`, `Status` (string 20), `TotalVnd long`, `ExpiresAt`, `CreatedAt`, `UpdatedAt`, `PaidAt?`, `CancelledAt?`. Index `(UserId, CreatedAt)`, `(Status, ExpiresAt)`.
- `BookingSeats`: PK `(BookingId, SeatId)`, `ShowtimeId`, `PriceVnd long` — lịch sử ghế của booking, không đổi khi ghế bị người khác giữ lại.
- `Payments`: `Id guid`, `BookingId`, `AmountVnd long`, `Status` (string 20), `ProviderReference` (100, null), `CreatedAt`, `UpdatedAt`. Index `BookingId`.

## Per repo: Booking-ticket (single repo)
- Modules: Domain (thuần, không EF attribute — cấu hình bằng `IEntityTypeConfiguration<T>` trong `src/Infrastructure/Persistence/Configurations/`), Application theo thư mục tính năng (`Movies/`, `Showtimes/`, `Auth/`, `Admin/`, `Bookings/`), mỗi service là `sealed class XService : IXService, IApplicationService`.
- Conventions:
  - Giờ hiện tại chỉ lấy từ `TimeProvider` được inject (`timeProvider.GetUtcNow().UtcDateTime`); cấm `DateTime.Now/UtcNow` trong src.
  - Mọi method async nhận và truyền `CancellationToken ct`.
  - Đọc dữ liệu: `AsNoTracking()` + `Select` ra DTO ngay trong query; không load cả entity để đọc vài cột.
  - Mọi thay đổi trạng thái ghế/booking/payment là **`ExecuteUpdateAsync` có điều kiện** (WHERE chứa trạng thái mong đợi) rồi kiểm số dòng — không đọc-sửa-ghi.
  - Mọi đơn vị công việc có transaction chạy trong `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`; bên trong delegate tạo entity mới và gọi `db.ChangeTracker.Clear()` ở đầu để chạy lại an toàn khi SQL Server retry (deadlock 1205). Không gọi cổng thanh toán bên trong delegate/transaction.
  - Enum lưu dạng chuỗi (`HasConversion<string>()`, max 20). Mọi `DateTime` đọc ra có `Kind = Utc` (converter chung trong `AppDbContext.ConfigureConventions`).
  - Controller mỏng: bind DTO request (record riêng, không bind entity), gọi service, trả kết quả. Không có logic nghiệp vụ hay truy vấn trong controller. Route `[Route("api/...")]`, chữ thường.
  - Nullable bật, `TreatWarningsAsErrors` bật (Directory.Build.props).
- When something fails:
  - Lỗi nghiệp vụ dự kiến: service ném `AppException(ErrorCodes.X, "english message")`. `AppExceptionHandler` (Api) đổi thành ProblemDetails theo `ErrorStatusMap`, log Information (không phải Error).
  - Model binding/validation lỗi → 400 `VALIDATION_FAILED` với `errors` theo field (cấu hình `InvalidModelStateResponseFactory`).
  - Exception khác → 500 `INTERNAL_ERROR`, `detail` chung chung, log Error kèm traceId; không lộ message/stack/SQL.
  - Sự cố concurrency ghế → 409 `SEAT_UNAVAILABLE`, không bao giờ 500.
  - Log: không ghi password, token, email đầy đủ (dùng userId).
- Commands (gốc repo):
  - build `dotnet build --nologo` · format `dotnet format --verify-no-changes` · test all `dotnet test --nologo`
  - one test class `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.<Folder>.<Class>"`
  - migration mới: `dotnet tool run dotnet-ef migrations add <Name> --project src/Infrastructure --startup-project src/Infrastructure --output-dir Persistence/Migrations`
  - migration khớp model: `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
  - web (trong `web/`): `npm run typecheck` · `npm run lint` · `npx vitest run <file>` · `npm run build`
- Running the app: chưa có SQL Server trên máy → Development dùng `Database:Provider=Sqlite` (file `cinemabooking.dev.db`, `EnsureCreated`). Bí mật qua user-secrets của `src/Api`: `Jwt:SigningKey` (≥ 32 byte), `Seed:AdminPassword`. API `dotnet run --project src/Api` → http://localhost:5080. Web `npm run dev` trong `web/` → http://localhost:5173, proxy `/api` → http://localhost:5080.

## Auth
- JWT HS256, issuer `CinemaBooking`, audience `CinemaBooking.Web`, lifetime `Jwt:LifetimeMinutes` (60), clock skew 30 s; claim `sub` (userId), `email`, `role`. Kiểm đủ chữ ký, thuật toán, hạn, issuer, audience.
- Token đọc từ header `Authorization: Bearer` hoặc, nếu không có header, từ cookie `cb_access` (HttpOnly, Secure, SameSite=Strict, Path=`/api`, hết hạn cùng token). Không cấu hình CORS: web đi qua proxy cùng origin.
- Password: `PasswordHasher<User>` của `Microsoft.Extensions.Identity.Core`. 8–128 ký tự. Email ≤ 256, chuẩn hóa `Trim().ToLowerInvariant()`.
- 401/403 của framework cũng trả ProblemDetails với code `UNAUTHORIZED` / `FORBIDDEN`.

## Review standards
- C-9/C-10/C-14/BE-16: giữ ghế, thanh toán, hủy đều là update có điều kiện + đếm dòng; gửi hai lần không tạo hai kết quả (thanh toán lặp trả 200 booking hiện tại, hủy lặp trả 200).
- BE-14/BE-15/C-5: không gọi cổng thanh toán trong transaction; charge trước rồi commit, commit thất bại thì refund; hủy vé đã thanh toán: commit DB trước (payment `RefundPending`), gọi refund sau.
- BE-17: email trùng do unique index quyết định (`IDbErrorClassifier`), không chỉ kiểm trước.
- BE-1/BE-2/BE-3/BE-4: mọi endpoint booking lọc theo `UserId` của người gọi ngay trong query (booking người khác → 404); request DTO riêng; response không có `BookingId` của ghế, `PasswordHash`.
- BE-5/BE-6: rate limit login/register theo IP (`RateLimiting:AuthPermitPerMinute`, mặc định 10); sai email và sai mật khẩu trả cùng `INVALID_CREDENTIALS` (verify một hash giả khi không có user). Token không thu hồi được trước hạn — chấp nhận, lifetime ngắn.
- BE-20/C-18: list có paging (tối đa 50) và thứ tự ổn định; suất chiếu giới hạn cửa sổ 14 ngày; tối đa `MaxSeatsPerBooking` ghế.
- BE-21: index như § Schema. BE-23/BE-24: một migration `InitialCreate`, gate kiểm model khớp migration.
- BE-29/BE-30: sweeper chịu được nhiều instance và chạy lặp (update có điều kiện), là `BackgroundService` được host sở hữu, lỗi mỗi vòng được log và vòng sau vẫn chạy.
- BE-33/C-20: `TimeProvider`, `CancellationToken`, không `.Result`; test dùng `FakeTimeProvider`, không đồng hồ thật (C-40).
- BE-38/BE-39/C-8: một dạng lỗi duy nhất (ProblemDetails + `code` + `retryable` + `traceId`); lỗi dự kiến không thành 500.
- C-19: tiền là `long` VND, tên có hậu tố `Vnd`. C-30/C-34/C-44: không bí mật trong repo; cấu hình validate lúc khởi động với thông báo nêu đúng key.
- WEB-2/WEB-3: web không giữ token trong storage (dùng cookie HttpOnly + `/api/auth/me`); redirect sau login chỉ nhận đường dẫn nội bộ bắt đầu bằng một `/` và không phải `//`.
- WEB-15/WEB-16/REACT-6/REACT-7: mỗi trang có trạng thái loading/empty/error + nút thử lại; nút gửi bị khóa khi đang gửi; mutation không tự retry; sau mutation invalidate đúng query key.
- C-21: web so sánh `code` của lỗi, không so text.

## Constraints / do-not-break
- Không commit bí mật: `appsettings*.json` không chứa SigningKey, mật khẩu admin hay mật khẩu SQL; `.env` bị gitignore, chỉ commit `.env.example`.
- Không thêm thư viện ngoài danh sách trong task (MediatR, AutoMapper, FluentValidation, Swashbuckle: **không**).
- Giữ nguyên `README.md` hiện có ngoài phần task-001 viết thêm. `.gitattributes` là `* text=auto eol=lf`: mọi file LF, khớp `end_of_line = lf` của `.editorconfig` (người dùng duyệt ở group 1).
- Assumed, not proven: semantics khóa của SQL Server (UPDATE có điều kiện dưới READ COMMITTED đánh giá lại điều kiện sau khi chờ khóa; retry strategy bắt deadlock 1205) — test SQLite không chứng minh được; xác nhận bằng test `[SqlServerFact]` (TC-35) khi có SQL Server (đặt biến môi trường `CINEMABOOKING_TEST_SQLSERVER`).
- Assumed, not proven: cookie `Secure` vẫn được trình duyệt lưu trên `http://localhost` (Chrome/Edge/Firefox coi localhost là secure context) — xác nhận bằng UI check của task-011.

## Lessons learned
- Mọi file văn bản dùng LF và có dòng trống cuối (`.gitattributes eol=lf` + `.editorconfig`); không tự đổi hai file này. Chạy `dotnet format whitespace` trước khi báo xong nếu đã sửa file .cs.
- Mọi lời gọi `IPaymentGateway` đi qua `PaymentGatewayCalls` (timeout theo `TimeProvider` + `WaitAsync`; refund không link với request).
- Attribute validation (`[Required]`, `[Range]`, …) trên request `record` đặt ở tham số constructor, không dùng target `property:` — MVC ném lỗi khi metadata nằm trên property của record.
