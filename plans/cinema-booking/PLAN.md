# Plan — Cinema Booking (hệ thống đặt vé xem phim)

_Drafted: 2027-01-01 · Status: done_

## Summary
Xây trọn hệ thống đặt vé xem phim trong repo trống `Booking-ticket`: ASP.NET Core Web API (.NET 10, Clean Architecture
5 project), EF Core với SQL Server (SQLite khi chạy dev/test vì máy chưa có SQL Server), auth JWT, giữ ghế 10 phút bằng
update có điều kiện, thanh toán giả lập, hủy vé có hoàn tiền, dọn booking hết hạn, và frontend React để duyệt phim,
chọn ghế, thanh toán, xem vé, cùng trang admin tạo suất chiếu. Bao gồm việc tuần 1: requirement tiếng Anh, ERD, sơ đồ
trạng thái, migration đầu tiên, dữ liệu mẫu.

## Environment
- Mode: single-repo
- Host root: C:/Coding/Booking ticket
- Plans root: plans/
- Code paths in specs are relative to: repo root
- Write guard: none
- After merge (host steps): none
- UI surface: web
- Review standards: auto
- Language: Tiếng Việt (requirement trong `docs/product-specs/requirements.md`, code, tên định danh, comment code: tiếng Anh)

## Affected repos / modules
| Repo or module | Role in this feature | Kind of change |
| --- | --- | --- |
| `src/Domain` | entity, enum, quy tắc giá/trạng thái | new |
| `src/Application` | use case, DTO, mã lỗi | new |
| `src/Infrastructure` | EF Core, migration, seed, JWT, hasher, cổng thanh toán giả | new |
| `src/Api` | controller, auth, xử lý lỗi, sweeper | new |
| `tests/Tests` | unit + integration test | new |
| `web` | React SPA | new |
| `docs` | requirement, ERD, sơ đồ trạng thái, RELIABILITY, SECURITY, design-docs | new |
| harness (gốc repo) | `CLAUDE.md`, `ARCHITECTURE.md`, `init.ps1` cho agent và người | new |

## Execution
- Mode: by-group
- UI check: none
- Git: none
- UI tooling: not needed
- `Status:` at the top goes `draft` → `awaiting-approval` → `executing` → `done` | `blocked`.

## References
- System context: `./SYSTEM-CONTEXT.md`
- Testcases (agreed BEFORE implementation): `./testcases.md`
- Task specs: `./tasks/`
- Execution trail (created when execution starts): `./PROGRESS.md`
- Findings and what became of them (created by the first triage): `./ISSUES.md`
- Readable view of all of the above, generated — do not edit: `./dashboard.html`

## Global acceptance criteria
- [x] `dotnet build`, `dotnet format --verify-no-changes`, `dotnet test` xanh; migration khớp model.
- [ ] Hai người không thể giữ cùng một ghế; thanh toán chỉ thành công khi ghế vẫn thuộc booking và chưa hết hạn. _(chứng minh trên SQLite; TC-35 trên SQL Server chưa chạy)_
- [x] Mọi lỗi API là ProblemDetails có `code` ổn định; không lỗi nghiệp vụ nào thành 500.
- [x] Repo không chứa bí mật; app chạy được ở dev chỉ với SQLite + user-secrets theo docs/getting-started.md.
- [ ] Web: duyệt phim → chọn ghế → giữ → thanh toán/hủy → xem vé chạy được từ đầu đến cuối; `npm run build` xanh. _(build, typecheck, lint, 98 test web xanh; luồng chạy thật chờ UI check bằng tay)_

## Testcase gate
- [x] User has reviewed and agreed to `testcases.md`. **Execution must not start before this
      box is ticked.**

## Tasks
| id | title | repo | group | depends_on | model | risk | ui_verify | status |
|----|-------|------|-------|-----------|-------|------|-----------|--------|
| task-001 | Scaffold solution, projects, tooling and repo hygiene | — | 1 | — | haiku | low | none | done |
| task-002 | Write requirements, ERD and booking state diagram | — | 1 | — | haiku | low | none | done |
| task-003 | Domain entities, EF Core persistence, initial migration and seed | — | 1 | task-001 | sonnet | high | none | done |
| task-004 | API host, error contract, options validation and test harness | — | 1 | task-003 | sonnet | high | none | done |
| task-005 | Read endpoints: movies, showtimes, seat map | — | 1 | task-004 | haiku | low | none | done |
| task-015 | Write the agent harness and durable docs (CLAUDE.md, ARCHITECTURE.md, init.ps1, docs) | — | 1 | — | haiku | low | none | done |
| task-006 | Register, login, logout, me with JWT and cookie | — | 2 | task-005 | sonnet | high | none | done |
| task-007 | Admin: list auditoriums and create showtime with seats | — | 2 | task-006 | sonnet | high | none | done |
| task-008 | Hold seats, booking reads and fake payment gateway | — | 3 | task-007 | sonnet | high | none | done |
| task-009 | Pay a booking with simulated payment | — | 3 | task-008 | sonnet | high | none | done |
| task-010 | Cancel a booking and sweep expired holds | — | 3 | task-008 | sonnet | high | none | done |
| task-011 | Web scaffold, API client, auth and routing | — | 4 | task-010 | sonnet | low | none | done |
| task-012 | Web: movies, showtimes, seat map and hold | — | 4 | task-011 | sonnet | low | none | done |
| task-013 | Web: booking page with pay/cancel and my bookings | — | 4 | task-011 | sonnet | low | none | done |
| task-014 | Web: admin create showtime page | — | 4 | task-011 | haiku | low | none | done |

## Groups — each one is a shippable slice

### Group 1 — Nền tảng tuần 1 + API đọc dữ liệu
- [x] Reachable: `GET /api/movies`, `GET /api/movies/{id}/showtimes`, `GET /api/showtimes/{id}/seats` chạy trên
      `dotnet run --project src/Api` với SQLite đã seed.
- [x] Demonstrable: integration test TC-6…TC-12 xanh; `docs/` có requirement, ERD, sơ đồ trạng thái; migration `InitialCreate`.
- [x] Harness: `CLAUDE.md` (có mục Feature-workflow host contract), `ARCHITECTURE.md`, `init.ps1` và `docs/` (README, RELIABILITY, SECURITY,
      design-docs/seat-hold) có mặt; `./init.ps1` chạy xanh từ trạng thái vừa clone.

### Group 2 — Tài khoản và quản trị suất chiếu
- [x] Reachable: `/api/auth/*`, `/api/admin/auditoriums`, `/api/admin/showtimes`.
- [x] Demonstrable: đăng ký → đăng nhập → `/me`; admin seed tạo được suất chiếu có ghế (TC-13…TC-27).

### Group 3 — Đặt vé: giữ ghế, thanh toán, hủy, hết hạn
- [x] Reachable: `POST /api/bookings`, `/pay`, `/cancel`, `GET /api/bookings/{id}`, `/mine`; sweeper chạy trong host.
- [x] Demonstrable: TC-28…TC-50 xanh (TC-35 skip khi không có SQL Server).

### Group 4 — Giao diện React
- [x] Reachable: `npm run dev` trong `web/` → http://localhost:5173, gọi API thật qua proxy.
- [x] Demonstrable: TC-51…TC-53 bằng vitest; TC-54…TC-62 theo UI check từng task.

## Gate
```gate
build      | group | . | dotnet build --nologo -m:{workers}
format     | group | . | dotnet format --verify-no-changes
test       | group | . | dotnet test --nologo -m:{workers}
migrations | group | . | dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure
web-types  | final | . | npm --prefix web run typecheck
web-lint   | final | . | npm --prefix web run lint
web-test   | final | . | npm --prefix web run test
web-build  | final | . | npm --prefix web run build
```

## Manual verification queue
| task | criterion left unverified | why | steps to check by hand |
|---|---|---|---|
| task-011 | Web scaffold, API client, auth and routing (TC-59, TC-60) | chưa ai mở app xem | `tasks\task-011.md` § UI check |
| task-012 | Web: movies, showtimes, seat map and hold (TC-52, TC-54, TC-55, TC-56) | chưa ai mở app xem | `tasks\task-012.md` § UI check |
| task-013 | Web: booking page with pay/cancel and my bookings (TC-57, TC-58, TC-61) | chưa ai mở app xem | `tasks\task-013.md` § UI check |
| task-014 | Web: admin create showtime page (TC-62) | chưa ai mở app xem | `tasks\task-014.md` § UI check |

## After execution / merge
- [ ] Write guard re-locked (e.g. grant file deleted), if any
- [ ] Host after-merge steps from Environment run
- [ ] Manual verification queue is empty, or the user has confirmed every open row

## Notes / open questions
- Đã quyết thay người dùng (đổi được trước khi duyệt): giá Vip = giá gốc + 20 000 ₫; hủy vé đã thanh toán được tới 30 phút
  trước giờ chiếu, hoàn tiền toàn bộ; giữ ghế đóng khi suất bắt đầu; thanh toán lặp/hủy lặp trả 200 không làm lại;
  tiền là số nguyên VND; token JWT 60 phút trong cookie HttpOnly, không thu hồi trước hạn; rate limit đăng nhập 10/phút/IP.
- Chưa có SQL Server/Docker: code viết cho SQL Server (migration, retry deadlock) nhưng chạy dev/test bằng SQLite. TC-35
  (tranh chấp thật) sẽ Skip cho tới khi có SQL Server. `docker-compose.yml` có sẵn để dùng sau.
- Refund thất bại để payment ở `RefundPending`; job thử lại refund nằm ngoài phạm vi.
- Người học có thể muốn tự viết lại requirement/ERD (task-002) để luyện — task vẫn tạo bản tham khảo.
