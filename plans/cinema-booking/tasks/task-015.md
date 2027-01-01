---
id: task-015
title: Write the agent harness and durable docs (CLAUDE.md, ARCHITECTURE.md, init.ps1, docs)
group: 1
depends_on: []
files:
  - CLAUDE.md   # new
  - ARCHITECTURE.md   # new
  - init.ps1   # new
  - docs/README.md   # new
  - docs/RELIABILITY.md   # new
  - docs/SECURITY.md   # new
  - docs/design-docs/seat-hold.md   # new
model: haiku
risk: low
ui_verify: none
status: done
---

## Objective
Biến repo thành nơi lưu mọi kiến thức cho agent và người (theo learn-harness-engineering): một `CLAUDE.md` ngắn chỉ
đường, bản đồ kiến trúc, một lệnh khởi động/kiểm tra chuẩn, và tài liệu lâu dài về độ tin cậy, bảo mật, lý do thiết kế
giữ ghế. Những file này sống lâu hơn plan `cinema-booking`.

## Definition of Done
- [x] `CLAUDE.md` ≤ 60 dòng, gồm đúng các mục: `Start here`, `Commands`, `Hard rules`, `Working with plans`,
      `End of session`, `Feature-workflow host contract`; mọi đường dẫn nó nhắc tới đều tồn tại sau group 1 (hoặc do task khác của group 1 tạo).
- [x] Mục `Feature-workflow host contract` có đủ khóa: `Mode`, `Host root`, `Plans root`, `Code paths relative to`,
      `Write guard`, `After merge`, `Review standards`, `Language`.
- [x] `ARCHITECTURE.md` có bảng domain, mô hình tầng, luật phụ thuộc, bảng cross-cutting, hot spots, change checklist.
- [x] `init.ps1 -DryRun` in ra các bước mà không chạy gì; không tham số thì chạy restore → build → test (→ web nếu có `web/package.json`) và thoát mã ≠ 0 ngay bước đầu tiên lỗi.
- [x] `docs/README.md` là mục lục `docs/` (một dòng cho mỗi file, kể cả ba file của task-002).
- [x] Không file nào chứa bí mật; mọi con số khớp SYSTEM-CONTEXT.md và PLAN.md § Notes.

## Wiring
- Adds: tài liệu và một script. Không có call site trong code.
- `CLAUDE.md` được Claude Code tự nạp cho mọi session/agent chạy trong repo (kể cả agent của group sau); `init.ps1` là đường
  khởi động chuẩn được `CLAUDE.md` nhắc tới.

## Context
Prose tiếng Việt, heading, tên khóa, lệnh, đường dẫn tiếng Anh. Nguồn sự thật: SYSTEM-CONTEXT.md (§ Conventions, § When
something fails, § Auth, § Review standards, § Constraints) và PLAN.md § Notes. Viết gọn: mỗi file chỉ những gì còn đúng
sau khi plan này xong, không lịch sử, không bản sao của SYSTEM-CONTEXT.md.

**CLAUDE.md** (file chỉ đường, không phải sổ tay):
- `Start here`: đọc `ARCHITECTURE.md`; tài liệu trong `docs/README.md`; plan đang chạy trong `plans/` (mỗi feature một thư mục).
- `Commands` (gốc repo): `./init.ps1` (đường chuẩn: restore, build, test); `dotnet build --nologo`; `dotnet test --nologo`;
  một lớp test `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.<Folder>.<Class>"`;
  `dotnet format --verify-no-changes`; migration mới và kiểm migration (đúng hai lệnh `dotnet-ef` ở SYSTEM-CONTEXT.md § Commands);
  chạy API `dotnet run --project src/Api` (http://localhost:5080); web trong `web/`: `npm run dev|typecheck|lint|test|build`.
- `Hard rules` (mỗi luật một dòng, ≤ 8 dòng): giờ chỉ qua `TimeProvider`; đổi trạng thái ghế/booking/payment bằng
  `ExecuteUpdateAsync` có điều kiện + đếm dòng (xem `docs/design-docs/seat-hold.md`); lỗi API là ProblemDetails với `code`
  trong `ErrorCodes`; không gọi cổng thanh toán trong transaction; không bí mật trong repo (user-secrets); không sửa migration
  đã tạo; không đánh dấu xong khi chưa chạy kiểm chứng.
- `Working with plans`: tính năng lớn đi qua feature-workflow, plan ở `plans/<slug>/`, trạng thái bằng
  `fw show plans/<slug>`; không sửa tay bảng Tasks; bài học dùng lại được ghi vào `plans/LESSONS.md`.
- `End of session`: `./init.ps1` vẫn xanh; tiến độ đã ghi trong plan; rủi ro còn lại đã ghi; không để thay đổi dở mà không ghi lại.
- `Feature-workflow host contract` (đúng tiêu đề này, dạng `- Key: value`):
  `Mode: single-repo` · `Host root: .` (thư mục chứa file này) · `Plans root: plans/` · `Code paths relative to: repo root` ·
  `Write guard: none` · `After merge: none` · `Review standards: auto` · `Language: Tiếng Việt (code, identifiers, code comments: English)`.

**ARCHITECTURE.md**:
- System shape: sản phẩm đặt vé xem phim; luồng chính duyệt phim → chọn ghế → giữ 10 phút → thanh toán → vé; runtime: Web API
  (`src/Api`), SPA (`web/`), background sweeper trong API; hành vi sản phẩm: `docs/product-specs/requirements.md`.
- Domain map (bảng: domain, sở hữu gì, entry point, spec): Catalog (phim, phòng, suất chiếu — `/api/movies`, `/api/showtimes`,
  `/api/admin/*`), Booking (giữ ghế, booking — `/api/bookings`), Payment (thanh toán/hoàn tiền giả lập — `/pay`, `/cancel`,
  `IPaymentGateway`), Identity (`/api/auth/*`), Web (`web/src/pages`).
- Layer model: `Domain → Application → Infrastructure → Api`, web chỉ nói chuyện với Api qua `/api`. Ghi tương ứng với mô hình
  của khóa học `Types → Config → Repo → Service → Runtime → UI` (Domain≈Types, Application≈Service, Infrastructure≈Repo/Config, Api≈Runtime, web≈UI).
- Hard dependency rules: Domain không tham chiếu project nào và không có attribute EF; Application không biết HTTP, SQL Server
  hay SQLite (chỉ `IAppDbContext` và các interface trong `Abstractions/`); Infrastructure cài interface của Application;
  controller không chứa logic nghiệp vụ hay truy vấn; web không giữ token trong JS; thêm thư viện phải ghi lý do trong plan.
- Cross-cutting (bảng concern, boundary, ghi chú): thời gian `TimeProvider`; lỗi `AppException` + `ErrorCodes` → `AppExceptionHandler`;
  auth `src/Api/Auth/` (JWT, cookie `cb_access`); thanh toán `IPaymentGateway`; cấu hình các section `Database`, `Jwt`, `Booking`,
  `Seed`, `RateLimiting` validate lúc khởi động; logging `ILogger` có cấu trúc, không PII.
- Current hot spots: giữ ghế / thanh toán / hủy (concurrency); chênh lệch SQLite (dev/test) và SQL Server (thật); sweeper chạy nhiều instance.
- Change checklist: đổi ranh giới → cập nhật file này; đổi lý do thiết kế → `docs/design-docs/`; luật nên có máy kiểm → thêm test/analyzer.

**init.ps1** (Windows PowerShell 5.1 và PowerShell 7 đều chạy được):
```
param([switch]$DryRun, [switch]$SkipWeb)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
```
Bước (mỗi bước in `==> <tên>` rồi chạy; sau lệnh native kiểm `$LASTEXITCODE -ne 0` → `Write-Error` tên bước và `exit $LASTEXITCODE`):
1. `dotnet tool restore` · 2. `dotnet build --nologo` · 3. `dotnet test --nologo --no-build` ·
4. nếu có `web/package.json` và không `-SkipWeb`: `npm ci --prefix web`, rồi `npm --prefix web run test`.
Cuối: in lệnh chạy app (`dotnet run --project src/Api`; `npm --prefix web run dev`) và nhắc đặt user-secrets `Jwt:SigningKey`,
`Seed:AdminPassword` nếu chưa có (kiểm bằng `dotnet user-secrets list --project src/Api` chỉ khi không `-DryRun`; chỉ in tên khóa thiếu,
không in giá trị). `-DryRun`: in từng bước và lệnh, không chạy gì, `exit 0`.

**docs/README.md**: mục lục: `product-specs/requirements.md`, `design-docs/erd.md`, `design-docs/booking-states.md`,
`design-docs/seat-hold.md`, `RELIABILITY.md`, `SECURITY.md`; một dòng mô tả mỗi file; quy ước: mỗi sự thật chỉ ở một file,
quyết định mới ghi ngay trong session quyết định.

**docs/RELIABILITY.md**: dạng lỗi (ProblemDetails, `code`, `retryable`, `traceId`, bảng mã → HTTP rút gọn trỏ về `ErrorCodes`);
hành vi khi lỗi: validation 400, lỗi dự kiến không thành 500, 500 không lộ chi tiết; retry: SQL Server `EnableRetryOnFailure(3)` qua
execution strategy, cổng thanh toán có timeout `Booking:PaymentTimeoutSeconds` và không retry tự động; sweeper mỗi
`Booking:ExpirySweepSeconds`, idempotent, lỗi một vòng được log; refund thất bại để `RefundPending` (chưa có job thử lại — nợ kỹ thuật);
khởi động: cấu hình sai thì dừng ngay với tên khóa; hạn chế đã biết: test chạy SQLite, tranh chấp thật chỉ kiểm khi có SQL Server (TC-35).

**docs/SECURITY.md**: bí mật chỉ qua user-secrets hoặc biến môi trường (`Jwt:SigningKey` ≥ 32 byte, `Seed:AdminPassword`,
connection string SQL Server, `MSSQL_SA_PASSWORD` trong `.env` không commit); mật khẩu băm bằng `PasswordHasher<User>`; JWT HS256 60 phút,
cookie HttpOnly/Secure/SameSite=Strict Path=/api, không thu hồi trước hạn (chấp nhận); rate limit login/register theo IP;
truy cập booking luôn lọc theo chủ; admin bằng policy `Admin`; log không chứa email, mật khẩu, token; web không dùng `dangerouslySetInnerHTML`, redirect chỉ nội bộ.

**docs/design-docs/seat-hold.md**: vấn đề (hai người cùng giữ một ghế); quyết định (một `UPDATE` có điều kiện trên
`ShowtimeSeats` trong transaction, đếm dòng, rollback nếu thiếu; ghế `Held` hết hạn được chiếm lại; thanh toán kiểm lại ghế
còn thuộc booking và chưa hết hạn; charge trước, commit sau, refund nếu commit thất bại); các phương án đã loại và lý do
(đọc rồi kiểm rồi ghi trong code — lọt khi song song; khóa bi quan/serializable cho cả luồng — chậm, dễ deadlock;
rowversion — không chạy giống nhau trên SQLite); vì sao có cả `ShowtimeSeats` và `BookingSeats`; cách kiểm (TC-28…TC-35).

## Constraints / Do NOT touch
- Không tạo `AGENTS.md`, `feature_list.json`, `claude-progress.md`, `session-handoff.md`: `plans/` đã giữ vai trò đó, thêm vào sẽ thành hai nguồn sự thật.
- Không sửa `README.md` (task-001) hay ba file của task-002. Không tạo `QUALITY_SCORE.md`, `FRONTEND.md`, `docs/references/` lúc này.

## Self-check
- Ở gốc repo (PowerShell): `powershell -NoProfile -Command "$e=$null; [System.Management.Automation.Language.Parser]::ParseFile((Resolve-Path init.ps1), [ref]$null, [ref]$e) | Out-Null; if ($e) { $e; exit 1 }"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File init.ps1 -DryRun`
- `(Get-Content CLAUDE.md).Count` ≤ 60
