# Booking ticket

## Công nghệ

- ASP.NET Core Web API (.NET 10), EF Core, xUnit.
- SQL Server (dùng sau này), SQLite (chạy dev).
- Web: React + TypeScript (Vite) trong thư mục `web/`.

## Chuẩn bị

```
dotnet tool restore
```

## Chạy dev bằng SQLite

```
dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên ≥ 32 ký tự>" --project src/Api
dotnet user-secrets set "Seed:AdminPassword" "<mật khẩu admin>" --project src/Api
dotnet run --project src/Api
```

API chạy tại http://localhost:5080.

Dev dùng SQLite với `EnsureCreated`: schema chỉ được tạo một lần, và dữ liệu mẫu chỉ có suất chiếu trong 3 ngày kể từ lần chạy đầu. Khi model đổi hoặc hết suất chiếu, dừng API, xóa file `src/Api/cinemabooking.dev.db` (tạo bởi `dotnet run --project src/Api`; xóa cả `-shm`, `-wal` nếu có) rồi chạy lại để tạo mới.

## Chạy test

```
dotnet test
```

## Dùng SQL Server sau này

1. Copy `.env.example` thành `.env` rồi đặt `MSSQL_SA_PASSWORD` (không commit `.env`).
2. Chạy `docker compose up -d`.
3. Đặt `Database:Provider=SqlServer` và `ConnectionStrings:Default` bằng user-secrets.

## Web

```
cd web
npm install
npm run dev
```

Web chạy tại http://localhost:5173, proxy `/api` sang http://localhost:5080.
