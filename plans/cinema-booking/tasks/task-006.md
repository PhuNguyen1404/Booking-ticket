---
id: task-006
title: Register, login, logout, me with JWT and cookie
group: 2
depends_on: [task-005]
files:
  - src/Application/Abstractions/IPasswordHasher.cs   # new
  - src/Application/Abstractions/ITokenIssuer.cs   # new
  - src/Application/Abstractions/IDbErrorClassifier.cs   # new
  - src/Application/Auth/AuthDtos.cs   # new
  - src/Application/Auth/IAuthService.cs   # new
  - src/Application/Auth/AuthService.cs   # new
  - src/Infrastructure/Auth/JwtOptions.cs   # new
  - src/Infrastructure/Auth/JwtTokenIssuer.cs   # new
  - src/Infrastructure/Auth/PasswordHasher.cs   # new
  - src/Infrastructure/Persistence/DbErrorClassifier.cs   # new
  - src/Infrastructure/Persistence/DbSeeder.cs
  - src/Infrastructure/DependencyInjection.cs
  - src/Api/Auth/AuthSetup.cs   # new
  - src/Api/Auth/AuthCookie.cs   # new
  - src/Api/Auth/AuthPolicies.cs   # new
  - src/Api/Auth/ClaimsPrincipalExtensions.cs   # new
  - src/Api/Controllers/AuthController.cs   # new
  - src/Api/Program.cs
  - tests/Tests/Support/AuthHelper.cs   # new
  - tests/Tests/Auth/AuthEndpointsTests.cs   # new
  - tests/Tests/Auth/AuthStartupTests.cs   # new
  - tests/Tests/Auth/RateLimitTests.cs   # new
model: sonnet
risk: high
ui_verify: none
status: in-progress
---

## Objective
Tài khoản người dùng: đăng ký, đăng nhập (JWT trong body và cookie HttpOnly), đăng xuất, `/me`; policy Admin; rate limit;
seed tài khoản admin từ cấu hình.

## Definition of Done
- [ ] Đăng ký hợp lệ → 201 `UserDto`, email đã chuẩn hóa, role `Customer`, DB lưu hash (TC-13).
- [ ] Email trùng khác hoa thường → 409 `EMAIL_TAKEN`, do unique index quyết định (TC-14).
- [ ] Dữ liệu sai → 400 `VALIDATION_FAILED` có `errors.email` / `errors.password` / `errors.fullName` (TC-15).
- [ ] Đăng nhập đúng → 200 `{ accessToken, expiresAt, user }`, cookie `cb_access` HttpOnly, Secure, SameSite=Strict, Path=/api; `/api/auth/me` 200 bằng cookie và bằng Bearer (TC-16).
- [ ] Sai mật khẩu và email lạ → cùng 401 `INVALID_CREDENTIALS`, cùng body trừ `traceId` (TC-17).
- [ ] Vượt `RateLimiting:AuthPermitPerMinute` → 429 `TOO_MANY_REQUESTS` + `Retry-After` (TC-18).
- [ ] Token sửa chữ ký, token hết hạn (clock +61m), không token → 401 `UNAUTHORIZED` ProblemDetails (TC-19).
- [ ] Logout → 204 và `Set-Cookie` xóa `cb_access` (TC-20).
- [ ] `Jwt:SigningKey` thiếu hoặc < 32 byte → host không khởi động, message có `Jwt:SigningKey` (TC-21).
- [ ] Seed admin từ `Seed:AdminEmail` + `Seed:AdminPassword`, không trùng khi khởi động lại; thiếu password → không tạo, log Warning (TC-22).

## Wiring
- Adds: `AuthService`, `JwtTokenIssuer`, `PasswordHasher`, `DbErrorClassifier`, `AuthSetup.AddCinemaAuth`, `AuthController`.
- Called from: `Program.cs` — `builder.Services.AddCinemaAuth(builder.Configuration)` sau `AddInfrastructure`;
  `app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();` sau `UseStatusCodePages()`, trước `MapControllers()`.
  `AddInfrastructure` đăng ký `IPasswordHasher`, `ITokenIssuer`, `IDbErrorClassifier` (singleton), `JwtOptions`.
- Reachable from: `/api/auth/register|login|logout|me`.

## Context
**Request/response** (`AuthDtos.cs`): `RegisterRequest(string Email, string Password, string FullName)` với
`[Required, EmailAddress, MaxLength(256)]`, `[Required, MinLength(8), MaxLength(128)]`, `[Required, MaxLength(100)]`;
`LoginRequest(string Email, string Password)` `[Required]`; `UserDto(int Id, string Email, string FullName, UserRole Role)`;
`LoginResult(string AccessToken, DateTime ExpiresAt, UserDto User)`. Attribute trên record dùng target `property:`.
`FullName` chỉ khoảng trắng → 400 (`Trim()` rồi kiểm rỗng trong service, ném `AppException(ValidationFailed)` với `FieldErrors["fullName"]`).

**AuthService** (`IAuthService`: `RegisterAsync`, `LoginAsync`, `GetMeAsync(int userId)`):
- Register: email `Trim().ToLowerInvariant()`; `Add` + `SaveChangesAsync`; bắt `DbUpdateException` mà
  `classifier.IsUniqueViolation(ex)` → `AppException(EmailTaken)`. Không kiểm tồn tại trước.
- Login: tìm theo email chuẩn hóa; không có user → vẫn gọi `hasher.Verify(DummyHash, password)` (DummyHash = hash tính một lần, static lazy) rồi ném `InvalidCredentials`; sai mật khẩu → `InvalidCredentials` cùng message `"Invalid email or password."`.
- `GetMeAsync` user không còn → `Unauthorized`.
- Log: userId, không bao giờ email/password/token.

**PasswordHasher**: bọc `Microsoft.AspNetCore.Identity.PasswordHasher<User>`; `Verify` coi `Success` và `SuccessRehashNeeded` là đúng.

**JwtOptions** (section `Jwt`): `Issuer`, `Audience`, `SigningKey`, `LifetimeMinutes` (1..1440).
**JwtTokenIssuer** (inject `IOptions<JwtOptions>`, `TimeProvider`): `JsonWebTokenHandler.CreateToken(SecurityTokenDescriptor)`
HS256, claims `sub`=Id, `email`, `role`=Role.ToString(); `IssuedAt`/`NotBefore` = now, `Expires` = now + lifetime.

**DbErrorClassifier.IsUniqueViolation**: duyệt chuỗi `InnerException`: `SqlException` Number 2601/2627, `SqliteException` `SqliteErrorCode` 19 với `SqliteExtendedErrorCode` 2067 (SQLITE_CONSTRAINT_UNIQUE) hoặc 1555 (PRIMARYKEY).

**AuthSetup.AddCinemaAuth(services, configuration)**:
- Đọc `JwtOptions` ngay; `SigningKey` null hoặc `Encoding.UTF8.GetByteCount < 32` → `InvalidOperationException("Configuration 'Jwt:SigningKey' is required and must be at least 32 bytes.")`.
- `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer()`; cấu hình bằng
  `AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<TimeProvider>((o, tp) => …)`:
  `MapInboundClaims = false`; `TokenValidationParameters`: ValidIssuer, ValidAudience, IssuerSigningKey, `ValidAlgorithms = [HmacSha256]`,
  `NameClaimType = "sub"`, `RoleClaimType = "role"`, `ClockSkew = 30s`, `LifetimeValidator` tự viết theo `tp.GetUtcNow()`
  (token có `expires` và `now < expires + skew`, `notBefore - skew <= now`) — để test đổi giờ bằng `FakeTimeProvider` được.
  `Events.OnMessageReceived`: không có header Authorization → lấy `Request.Cookies["cb_access"]`.
  `Events.OnChallenge`: `HandleResponse()`, ghi ProblemDetails 401 (`code` `UNAUTHORIZED`) qua `IProblemDetailsService`.
  `Events.OnForbidden`: ProblemDetails 403 (`FORBIDDEN`).
- `AddAuthorization(o => o.AddPolicy(AuthPolicies.Admin, p => p.RequireRole("Admin")))`.
- `AddRateLimiter`: policy tên `"auth"`, `RateLimitPartition.GetFixedWindowLimiter(remoteIp ?? "unknown", PermitLimit = RateLimiting:AuthPermitPerMinute, Window = 1 phút, QueueLimit = 0)`;
  `OnRejected`: status 429, header `Retry-After` (từ `MetadataName.RetryAfter` nếu có, không thì `60`), ProblemDetails `TOO_MANY_REQUESTS`.

**AuthCookie**: `Append(HttpResponse, string token, DateTime expiresAt)` — `HttpOnly`, `Secure`, `SameSite=Strict`, `Path="/api"`,
`Expires`; `Delete(HttpResponse)` cùng Path/SameSite/Secure.

**AuthController** `[Route("api/auth")]`: `register` (`[EnableRateLimiting("auth")]`, 201 `Created("/api/auth/me", dto)`),
`login` (`[EnableRateLimiting("auth")]`, đặt cookie), `logout` (204, xóa cookie, không cần đăng nhập), `me` (`[Authorize]`, dùng `User.GetUserId()`).

**ClaimsPrincipalExtensions.GetUserId()**: parse claim `sub` thành `int`; lỗi → `AppException(Unauthorized)`.

**DbSeeder**: thêm phần admin chạy MỖI lần `SeedAsync` (kể cả khi đã có phim) — `SeedAsync` hiện `return` sớm khi đã có phim, nên gọi phần admin TRƯỚC lệnh return đó; bỏ dòng `_ = options;`, inject thêm `IPasswordHasher`: có `AdminEmail`
và `AdminPassword` → nếu chưa có user email đó (chuẩn hóa) thì tạo role `Admin`, FullName `Administrator`; có email
mà thiếu password → `LogWarning("Seed:AdminPassword not set; admin user not created.")`.

**Test**:
- `AuthHelper` đúng chữ ký § Shared names: customer → register email ngẫu nhiên `u-{Guid:N}@test.local`, mật khẩu `Passw0rd!`, login, client có header Bearer; admin → login `admin@test.local` / `Admin#12345` (cấu hình factory).
- Kiểm cookie bằng header `Set-Cookie` thô (chứa `httponly`, `secure`, `samesite=strict`, `path=/api`, không phân biệt hoa thường).
  Gửi cookie thủ công qua header `Cookie: cb_access=…` (client test không tự giữ cookie Secure trên http).
- TC-19 hết hạn: login, `factory.Clock.Advance(TimeSpan.FromMinutes(61))`, gọi `/me` → 401.
- TC-18 dùng factory riêng với `Configure(d => d["RateLimiting:AuthPermitPerMinute"] = "3")`.
- TC-21, TC-22 thiếu password dùng factory riêng với cấu hình tương ứng (`Seed:AdminPassword` = "" ).

## Rules for this task
- BE-5, BE-6, BE-13, BE-17, C-31: như SYSTEM-CONTEXT.md § Review standards.

## Constraints / Do NOT touch
- Không CORS. Không lưu token trong DB. Không thêm endpoint ngoài 4 cái trên.
- Chỉ thêm dòng vào `Program.cs` và `DependencyInjection.cs`, không viết lại phần của task trước.

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Auth"`
