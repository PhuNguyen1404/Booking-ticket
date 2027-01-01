# Chạy dự án

## Chuẩn bị

- .NET SDK 10, Node.js 22.22 trở lên.
- Ở gốc repo:

```
dotnet tool restore
```

## Chạy API bằng SQLite (dev)

```
dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên ≥ 32 ký tự>" --project src/Api
dotnet user-secrets set "Seed:AdminPassword" "<mật khẩu admin>" --project src/Api
dotnet run --project src/Api
```

API chạy tại http://localhost:5080. Tài khoản admin mẫu: `admin@cinema.local` với mật khẩu vừa đặt.

Dev dùng SQLite với `EnsureCreated`: schema chỉ được tạo một lần, và dữ liệu mẫu chỉ có suất chiếu trong 3 ngày kể từ lần chạy đầu. Khi model đổi hoặc hết suất chiếu, dừng API, xóa file `src/Api/cinemabooking.dev.db` (xóa cả `-shm`, `-wal` nếu có) rồi chạy lại để tạo mới.

## Chạy web

```
cd web
npm install
npm run dev
```

Web chạy tại http://localhost:5173, proxy `/api` sang http://localhost:5080 (API phải đang chạy).

## Chạy test

```
dotnet test
```

```
cd web
npm run test
```

Hoặc chạy `./init.ps1` ở gốc repo để restore, build và chạy toàn bộ test một lượt.

## Dùng SQL Server

1. Copy `.env.example` thành `.env` rồi đặt `MSSQL_SA_PASSWORD` (không commit `.env`).
2. Chạy `docker compose up -d`.
3. Đặt `Database:Provider=SqlServer` và `ConnectionStrings:Default` bằng user-secrets.
4. Muốn chạy test tranh chấp ghế thật (TC-35), đặt biến môi trường `CINEMABOOKING_TEST_SQLSERVER` trỏ tới SQL Server đó.
