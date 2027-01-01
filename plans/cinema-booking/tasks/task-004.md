---
id: task-004
title: API host, error contract, options validation and test harness
group: 1
depends_on: [task-003]
files:
  - src/Application/DependencyInjection.cs   # new
  - src/Application/Common/IApplicationService.cs   # new
  - src/Application/Common/AppException.cs   # new
  - src/Application/Common/ErrorCodes.cs   # new
  - src/Application/Common/Paging.cs   # new
  - src/Application/Common/BookingOptions.cs   # new
  - src/Api/Program.cs
  - src/Api/Errors/AppExceptionHandler.cs   # new
  - src/Api/Errors/ErrorStatusMap.cs   # new
  - src/Api/Errors/ProblemDetailsSetup.cs   # new
  - tests/Tests/Support/CinemaApiFactory.cs   # new
  - tests/Tests/Support/TestData.cs   # new
  - tests/Tests/Api/ErrorHandlingTests.cs   # new
  - tests/Tests/Api/PagingTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: done
---

## Objective
Dựng host API và hợp đồng lỗi duy nhất (ProblemDetails + `code` + `retryable` + `traceId`), đăng ký Application/Infrastructure,
validate cấu hình lúc khởi động, và bộ khung test integration mà mọi task sau dùng.

## Definition of Done
- [x] Exception không lường trước → 500, `code` `INTERNAL_ERROR`, `retryable` true, có `traceId`, body không chứa message gốc hay stack (TC-11).
- [x] `Booking:HoldMinutes=0` → host không khởi động, exception có chữ `Booking:HoldMinutes` (TC-12).
- [x] `Paging.Normalize` ném `AppException(VALIDATION_FAILED)` với page 0 hoặc pageSize 51; mặc định (1, 20) (unit test trong `PagingTests`; TC-7 ở task-005 kiểm qua HTTP).
- [x] `AppException` với code bất kỳ trong `ErrorCodes` → đúng HTTP status theo bảng SYSTEM-CONTEXT.md § Contracts; `errors` có khi `FieldErrors` có; `Extensions` được chép vào ProblemDetails.
- [x] Lỗi model binding (JSON sai, field `[Required]` thiếu) → 400 `VALIDATION_FAILED` với `errors` theo field.
- [x] Route không tồn tại → 404 ProblemDetails `code` `NOT_FOUND`.
- [x] `CinemaApiFactory` dựng app với SQLite in-memory đã seed và `FakeTimeProvider`; `TestData.CreateShowtimeAsync` tạo suất có ghế.

## Wiring
- Adds: `AddApplication`, `AppExceptionHandler`, `ProblemDetailsSetup.AddCinemaProblemDetails(IServiceCollection)`.
- Called from: `src/Api/Program.cs` (task này).
- Reachable from: mọi request; factory dùng bởi test của task-005 trở đi.

## Context
**Program.cs** (thứ tự):
```
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCinemaProblemDetails();          // ProblemDetails + InvalidModelStateResponseFactory + exception handler
builder.Services.AddOpenApi();
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
var app = builder.Build();
await DatabaseInitializer.InitializeAsync(app.Services, CancellationToken.None);
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.Run();
public partial class Program;
```
task-006 chèn auth/rate limit, task-010 chèn hosted service — để chỗ trống hợp lý, không làm gì thêm.

**ProblemDetailsSetup.AddCinemaProblemDetails**:
- `AddProblemDetails(o => o.CustomizeProblemDetails = ctx => …)`: thêm `traceId` = `Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier`;
  nếu chưa có extension `code` → gán theo status: 400 `VALIDATION_FAILED`, 401 `UNAUTHORIZED`, 403 `FORBIDDEN`,
  404 `NOT_FOUND`, 429 `TOO_MANY_REQUESTS`, ≥ 500 `INTERNAL_ERROR`; nếu chưa có `retryable` → true với 429, 500, 502, 503,
  còn lại false. Với 500 đặt `detail` = `"An unexpected error occurred."`.
- `Configure<ApiBehaviorOptions>(o => o.InvalidModelStateResponseFactory = …)` → `ValidationProblemDetails` 400 có
  `code` `VALIDATION_FAILED` (đi qua `IProblemDetailsService` để được customize như trên).
- `AddExceptionHandler<AppExceptionHandler>()`.

**AppExceptionHandler : IExceptionHandler**:
- `AppException` → status từ `ErrorStatusMap.StatusFor(code)`, `title` = message, `code`, `retryable`
  (`ErrorStatusMap.IsRetryable(code)`: `SEAT_UNAVAILABLE`, `PAYMENT_PROVIDER_ERROR`, `TOO_MANY_REQUESTS`, `INTERNAL_ERROR`),
  `errors` từ `FieldErrors`, mọi cặp trong `Extensions`; log `Information` (code, path). Ghi bằng `IProblemDetailsService.WriteAsync`.
- Exception khác → trả `false` để middleware mặc định viết 500 (customize thêm code/detail như trên); log `Error` do framework.
- `OperationCanceledException` khi `RequestAborted` → trả true, không ghi body (client đã đi).

**ErrorStatusMap**: `static int StatusFor(string code)` theo bảng § Contracts; code lạ → 500.

**AddApplication(services, configuration)**:
- Quét `typeof(DependencyInjection).Assembly`: mọi class không abstract, không generic, cài `IApplicationService` → `AddScoped(type)`
  và `AddScoped(iface, sp => sp.GetRequiredService(type))` cho mỗi interface khác `IApplicationService`.
- `AddOptions<BookingOptions>().Bind(configuration.GetSection("Booking")).ValidateDataAnnotations().ValidateOnStart()`.
  `BookingOptions`: mỗi `[Range]` có `ErrorMessage` nêu key đầy đủ, ví dụ `"Booking:HoldMinutes must be between 1 and 60."`.

**CinemaApiFactory** (`WebApplicationFactory<Program>`, `IAsyncLifetime` không bắt buộc):
- `ConfigureWebHost`: `UseEnvironment("Testing")`; đặt **mỗi** cấu hình bằng `builder.UseSetting(key, value)` (để Program
  đọc được ngay lúc `AddInfrastructure`): `Database:Provider=Sqlite`, `ConnectionStrings:Default=Data Source=file:cb-{Guid}?mode=memory&cache=shared`,
  `Seed:Enabled=true`, `Seed:AdminEmail=admin@test.local`, `Seed:AdminPassword=Admin#12345`,
  `Jwt:SigningKey=test-signing-key-only-for-automated-tests-0123456789` (khóa giả chỉ cho test), `RateLimiting:AuthPermitPerMinute=1000`,
  `Booking:ExpirySweepEnabled=false`, rồi các giá trị người gọi đưa qua `Configure(...)` (ghi đè).
- Mở và giữ một `SqliteConnection` tới cùng connection string trước khi host khởi động (in-memory DB sống khi còn một kết nối); đóng trong `Dispose`.
- `ConfigureTestServices`: `RemoveAll<TimeProvider>()`, `AddSingleton<TimeProvider>(Clock)`, rồi các action từ `ConfigureServices(...)`.
- `Clock = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero))`.
- `ExecuteDbAsync` tạo scope và lấy `AppDbContext`.
- `Configure`/`ConfigureServices` sau khi host đã tạo → `InvalidOperationException`.

**TestData** đúng chữ ký § Shared names. `CreateShowtimeAsync`: lấy phim seed có `Id` nhỏ nhất, ghế của phòng, tạo
`Showtime` (`EndsAt` theo `ShowtimeRules`) + `ShowtimeRules.CreateSeats`, lưu, trả entity.

**ErrorHandlingTests**: TC-11 — `factory.ConfigureServices(s => s.AddSingleton<IStartupFilter>(new ThrowingStartupFilter()))`
với middleware ném `InvalidOperationException("secret detail")` khi path là `/__test/throw`; kiểm status, `code`,
`retryable`, không có `secret detail`, không có `   at ` (stack). Route lạ → 404 `NOT_FOUND`. TC-12 — factory với
`Configure(d => d["Booking:HoldMinutes"] = "0")`, `CreateClient()` ném exception có `Booking:HoldMinutes`.
Thêm một test cho `AppException` → ProblemDetails: `IStartupFilter` ném `new AppException(ErrorCodes.SeatUnavailable, "x") { Extensions = new Dictionary<string, object?> { ["unavailableSeatIds"] = new[] { 1 } } }` → 409, `retryable` true, có `unavailableSeatIds`.

Tên hằng `ErrorCodes` là PascalCase, giá trị là chuỗi SCREAMING_CASE: `ValidationFailed = "VALIDATION_FAILED"`, … đủ danh sách § Contracts.

## Rules for this task
- Lỗi dự kiến không bao giờ thành 500; lỗi lạ không lộ chi tiết (C-8, BE-38, BE-39).

## Constraints / Do NOT touch
- Không thêm Swashbuckle, FluentValidation, MediatR. Không sửa file của task-003 trừ khi build bắt buộc (khi đó ghi lý do vào báo cáo).

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Api"`
