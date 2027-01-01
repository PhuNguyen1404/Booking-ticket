---
id: task-001
title: Scaffold solution, projects, tooling and repo hygiene
group: 1
depends_on: []
files:
  - CinemaBooking.slnx   # new
  - global.json   # new
  - Directory.Build.props   # new
  - .gitignore   # new
  - .editorconfig   # new
  - .config/dotnet-tools.json   # new
  - docker-compose.yml   # new
  - .env.example   # new
  - README.md
  - src/Domain/Domain.csproj   # new
  - src/Application/Application.csproj   # new
  - src/Infrastructure/Infrastructure.csproj   # new
  - src/Api/Api.csproj   # new
  - src/Api/Program.cs   # new
  - src/Api/Properties/launchSettings.json   # new
  - src/Api/appsettings.json   # new
  - src/Api/appsettings.Development.json   # new
  - tests/Tests/Tests.csproj   # new
model: haiku
risk: low
ui_verify: none
status: done
---

## Objective
Dựng khung solution .NET 10 theo spec (5 project, tham chiếu, gói NuGet, công cụ EF), cấu hình chung và vệ sinh repo,
để mọi task sau chỉ thêm code mà không phải sửa `.csproj`.

## Definition of Done
- [x] `dotnet build --nologo` ở gốc repo thành công, 0 warning.
- [x] `dotnet test --nologo` chạy được (0 test là chấp nhận được).
- [x] `dotnet tool run dotnet-ef --version` in ra phiên bản 10.0.x.
- [x] Không còn file mẫu: `Class1.cs`, `WeatherForecast.cs`, `Controllers/WeatherForecastController.cs`, `Api.http`, `UnitTest1.cs`.
- [x] `git status` không hiện `bin/`, `obj/`, `*.db`, `.env`, `web/node_modules/`.
- [x] Không file nào chứa mật khẩu, khóa ký JWT hay connection string có mật khẩu.

## Wiring
- Adds: solution và project rỗng; `Program.cs` tối thiểu. Không có call site nghiệp vụ — task-004 viết lại `Program.cs`.

## Context
Chạy ở gốc repo (`C:/Coding/Booking ticket`). Repo đã có `README.md`, `.gitattributes` và `.git`.

1. Lệnh tạo (sau đó chỉnh theo các bước dưới):
   ```
   dotnet new sln -n CinemaBooking            # tạo CinemaBooking.slnx
   dotnet new classlib -o src/Domain
   dotnet new classlib -o src/Application
   dotnet new classlib -o src/Infrastructure
   dotnet new webapi --use-controllers -o src/Api
   dotnet new xunit -o tests/Tests
   dotnet sln CinemaBooking.slnx add src/Domain src/Application src/Infrastructure src/Api tests/Tests
   dotnet add src/Application reference src/Domain
   dotnet add src/Infrastructure reference src/Application
   dotnet add src/Api reference src/Application src/Infrastructure
   dotnet add tests/Tests reference src/Api src/Application src/Infrastructure
   dotnet new gitignore
   dotnet new editorconfig
   dotnet new tool-manifest
   dotnet user-secrets init --project src/Api
   ```
2. Trong mỗi `.csproj` của src và tests: thêm `<RootNamespace>` và `<AssemblyName>` = `CinemaBooking.Domain`,
   `CinemaBooking.Application`, `CinemaBooking.Infrastructure`, `CinemaBooking.Api`, `CinemaBooking.Tests`. Bỏ
   `TargetFramework`, `Nullable`, `ImplicitUsings` khỏi từng csproj vì đã có trong `Directory.Build.props`.
3. `Directory.Build.props`: `TargetFramework net10.0`, `Nullable enable`, `ImplicitUsings enable`,
   `TreatWarningsAsErrors true`, `WarningsNotAsErrors NU1901;NU1902;NU1903;NU1904` (cảnh báo lỗ hổng gói không được
   làm gãy build bất ngờ), `InternalsVisibleTo` không đặt ở đây.
4. `global.json`: `{ "sdk": { "version": "10.0.300", "rollForward": "latestFeature" } }`.
5. Gói NuGet — **ghim phiên bản**: với mọi gói `Microsoft.EntityFrameworkCore.*`, `Microsoft.AspNetCore.*`,
   `Microsoft.Extensions.*` dùng bản 10.0.x cao nhất (`dotnet package search <id> --exact-match`); KHÔNG dùng 11.x
   (solution là .NET 10). `Microsoft.IdentityModel.JsonWebTokens`: bản stable mới nhất.
   - Application: `Microsoft.EntityFrameworkCore.Relational`, `Microsoft.Extensions.Options.ConfigurationExtensions`,
     `Microsoft.Extensions.Options.DataAnnotations`. Thêm `<InternalsVisibleTo Include="CinemaBooking.Tests" />`.
   - Infrastructure: `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Sqlite`,
     `Microsoft.EntityFrameworkCore.Design` (với `PrivateAssets=all`), `Microsoft.Extensions.Identity.Core`,
     `Microsoft.IdentityModel.JsonWebTokens`. Thêm `<InternalsVisibleTo Include="CinemaBooking.Tests" />`.
   - Api: giữ `Microsoft.AspNetCore.OpenApi` của template; thêm `Microsoft.AspNetCore.Authentication.JwtBearer`.
     Thêm `<InternalsVisibleTo Include="CinemaBooking.Tests" />`.
   - Tests: giữ gói của template (xunit 2.x, VSTest); thêm `Microsoft.AspNetCore.Mvc.Testing`,
     `Microsoft.Extensions.TimeProvider.Testing`.
   - Công cụ: `dotnet tool install dotnet-ef --version <10.0.x cao nhất>` (vào `.config/dotnet-tools.json`).
6. `.gitignore`: thêm cuối file `*.db`, `*.db-shm`, `*.db-wal`, `.env`, `web/node_modules/`, `web/dist/`.
7. `.editorconfig`: thêm khối
   ```
   [**/Migrations/*.cs]
   generated_code = true
   ```
8. `src/Api/Program.cs` tối thiểu: `AddControllers()`, `MapControllers()`, `Run()`, và dòng cuối
   `public partial class Program;` (cho WebApplicationFactory).
9. `launchSettings.json`: chỉ profile `http`, `applicationUrl` `http://localhost:5080`, `launchBrowser false`,
   `ASPNETCORE_ENVIRONMENT=Development`.
10. `appsettings.json` (giữ `Logging`, `AllowedHosts` của template) thêm:
    ```json
    "Database": { "Provider": "SqlServer", "MigrateOnStartup": false },
    "Jwt": { "Issuer": "CinemaBooking", "Audience": "CinemaBooking.Web", "LifetimeMinutes": 60 },
    "Booking": { "HoldMinutes": 10, "MaxSeatsPerBooking": 8, "CancelCutoffMinutes": 30, "ExpirySweepSeconds": 60, "ExpirySweepEnabled": true, "PaymentTimeoutSeconds": 10 },
    "Seed": { "Enabled": false },
    "RateLimiting": { "AuthPermitPerMinute": 10 }
    ```
    `appsettings.Development.json` thêm:
    ```json
    "Database": { "Provider": "Sqlite", "MigrateOnStartup": true },
    "ConnectionStrings": { "Default": "Data Source=cinemabooking.dev.db" },
    "Seed": { "Enabled": true, "AdminEmail": "admin@cinema.local" }
    ```
11. `docker-compose.yml`: service `sqlserver`, image `mcr.microsoft.com/mssql/server:2022-latest`, env
    `ACCEPT_EULA: "Y"`, `MSSQL_SA_PASSWORD: ${MSSQL_SA_PASSWORD}`, port `1433:1433`, named volume `mssql-data`.
    `.env.example`: `MSSQL_SA_PASSWORD=ChangeMe_Str0ng!` kèm comment "copy to .env; never commit .env".
12. `README.md`: giữ dòng hiện có, thêm các mục (tiếng Việt): Công nghệ; Chuẩn bị (`dotnet tool restore`); Chạy dev bằng
    SQLite:
    ```
    dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên ≥ 32 ký tự>" --project src/Api
    dotnet user-secrets set "Seed:AdminPassword" "<mật khẩu admin>" --project src/Api
    dotnet run --project src/Api
    ```
    Chạy test (`dotnet test`); Dùng SQL Server sau này (copy `.env.example` → `.env`, `docker compose up -d`, đặt
    `Database:Provider=SqlServer` và `ConnectionStrings:Default` bằng user-secrets); Web (`cd web`, `npm install`,
    `npm run dev`).

## Constraints / Do NOT touch
- Không đụng `.gitattributes`. Không thêm gói ngoài danh sách. Không thêm project khác.
- Không commit, không push.

## Self-check
- Ở gốc repo: `dotnet build --nologo` · `dotnet test --nologo` · `dotnet tool run dotnet-ef --version` · `git status --short`
