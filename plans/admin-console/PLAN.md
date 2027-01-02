# Plan: Admin console (dashboard, quản lý phim, suất chiếu, combo)

_Drafted: 2027-01-02 · Status: done_

## Summary
Mở rộng khu admin, gồm ba phần:
- quản lý phim và suất chiếu (thêm, sửa, xóa, ẩn);
- quản lý combo bắp nước; khách chọn combo ở trang booking và thanh toán cùng vé;
- dashboard thống kê số vé và doanh thu theo phim trong một khoảng ngày, để biết phim nào được xem nhiều.

Dữ liệu đã có booking thì không xóa được, chỉ ẩn được. Suất đã có booking thì không sửa được.

## Environment
- Mode: single-repo
- Host root: C:\Coding\Booking ticket
- Plans root: plans/
- Code paths in specs are relative to: repo root
- Write guard: none
- After merge (host steps): none
- UI surface: web
- Review standards: auto
- Language: Tiếng Việt (code, identifiers, code comments: English)

## Affected repos / modules
| Repo or module | Role in this feature | Kind of change |
| --- | --- | --- |
| `src/Domain`, `src/Infrastructure/Persistence` | cờ ẩn, combo, 2 migration, seed combo | new / modify |
| `src/Application` | service admin phim, suất, combo, dashboard; lọc ẩn; thanh toán kèm combo | new / modify |
| `src/Api/Controllers` | `AdminMoviesController`, `AdminCombosController`, `AdminDashboardController`, `CombosController`; mở rộng `AdminController` | new / modify |
| `web/src` | trang `/admin/*`, `AdminNav`, combo ở `BookingPage` | new / modify |
| `docs/`, `ARCHITECTURE.md` | requirement, ERD, domain map | modify |

## Impact / ripple analysis
| Change | Consumers affected | Mitigation |
| --- | --- | --- |
| Truy vấn công khai lọc `IsActive` | `MoviesPage`, `MovieShowtimesPage`, `SeatMapPage`, test API hiện có | mặc định `true` cho dữ liệu cũ (TC-5); test cũ phải còn xanh |
| `BookingDto` thêm `Combos` | web `BookingPage`, `types.ts`, test đọc booking | chỉ thêm field ở cuối (BE-25); task-207 sửa mọi chỗ tạo DTO |
| `PayBookingRequest` thêm `Combos` | web `BookingPage`, test thanh toán | không bắt buộc; thiếu thì hành vi cũ (TC-45) |
| `IDbErrorClassifier` thêm method | `DbErrorClassifier`, test double nếu có | task-201 cài cả hai |
| Link `Tạo suất chiếu` trong `Layout` thành `Quản trị` | người dùng admin | `/admin/showtimes/new` vẫn chạy |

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
- [x] Admin thêm, sửa, ẩn, xóa được phim và suất chiếu. Dữ liệu đã có booking bị chặn xóa, báo lỗi rõ ràng.
- [x] Phim hoặc suất bị ẩn không còn hiện với khách và không giữ ghế được; booking đã có vẫn dùng bình thường.
- [x] Admin quản lý được combo; khách chọn combo ở trang booking, số tiền thu và hoàn gồm cả combo.
- [x] Dashboard hiện xếp hạng phim theo số vé đã thanh toán, có doanh thu vé và combo, lọc được theo khoảng ngày.
- [x] Chỉ admin truy cập được `/api/admin/*` và `/admin/*`.

## Testcase gate
- [x] User has reviewed and agreed to `testcases.md`. **Execution must not start before this
      box is ticked.**

## Tasks
| id | title | repo | group | depends_on | model | risk | ui_verify | status |
|----|-------|------|-------|-----------|-------|------|-----------|--------|
| task-201 | Add movie and showtime visibility, RESOURCE_IN_USE and FK violation detection | — | 1 | — | sonnet | high | none | done |
| task-202 | Admin movies API: list, detail, create, update, visibility, delete | — | 1 | task-201 | sonnet | high | none | done |
| task-203 | Admin showtimes API: list, update, visibility, delete | — | 1 | task-201 | sonnet | high | none | done |
| task-204 | Web: admin navigation, movies list and movie form | — | 1 | — | sonnet | low | none | done |
| task-205 | Web: admin showtimes list and edit mode of the showtime form | — | 1 | task-204 | sonnet | low | none | done |
| task-206 | Combos: entities, migration, seed, admin and public API | — | 2 | — | sonnet | high | none | done |
| task-207 | Pay a booking with combos | — | 2 | task-206 | sonnet | high | none | done |
| task-208 | Web: admin combos page | — | 2 | — | sonnet | low | none | done |
| task-209 | Web: choose combos on the booking page | — | 2 | task-208 | sonnet | low | none | done |
| task-210 | Admin dashboard API: movie sales report | — | 3 | — | sonnet | low | none | done |
| task-211 | Web: admin dashboard page | — | 3 | — | sonnet | low | none | done |
| task-212 | Update requirements, ERD and architecture docs | — | 3 | — | haiku | low | none | done |

`status`: `todo` → `in-progress` → `implemented` (written, its group not checked yet) → `done`;
or `blocked` | `needs-human`. `ui_verify`: `none` until the user switches the UI check on, then
`browser` | `mobile`.

## Groups — each one is a shippable slice

### Group 1 — Quản lý phim và suất chiếu
- [x] Reachable: `/api/admin/movies*`, `/api/admin/showtimes*`; web `/admin/movies`, `/admin/movies/new`,
      `/admin/movies/:movieId/edit`, `/admin/showtimes`, `/admin/showtimes/:showtimeId/edit`, mở từ link `Quản trị` trong `Layout`.
- [x] Demonstrable: TC-1…TC-30 xanh; admin tạo, sửa, ẩn, xóa phim và suất trên web.

### Group 2 — Combo bắp nước
- [x] Reachable: `/api/admin/combos*`, `GET /api/combos`, `combos` trong `POST /api/bookings/{id}/pay`; web
      `/admin/combos` và bộ chọn combo trong `BookingPage`.
- [x] Demonstrable: TC-33…TC-50 xanh; khách thanh toán vé kèm combo, hủy vé được hoàn đủ.

### Group 3 — Dashboard và tài liệu
- [x] Reachable: `GET /api/admin/dashboard/movie-sales`; web `/admin` (mục `Tổng quan` của `AdminNav`, đích của link `Quản trị`).
- [x] Demonstrable: TC-52…TC-59, TC-61 xanh; `docs/` và `ARCHITECTURE.md` mô tả đúng khu admin và combo.

## Gate
```gate
build      | group | . | dotnet build --nologo -m:{workers}
format     | group | . | dotnet format --verify-no-changes
test       | group | . | dotnet test --nologo -m:{workers}
migrations | group | . | dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure
web-types  | group | . | npm --prefix web run typecheck
web-lint   | group | . | npm --prefix web run lint
web-test   | group | . | npm --prefix web run test
web-build  | final | . | npm --prefix web run build
```

## Manual verification queue
| task | criterion left unverified | why | steps to check by hand |
|---|---|---|---|
| task-204 | Web: admin navigation, movies list and movie form (TC-31, TC-32) | chưa ai mở app xem | `tasks\task-204.md` § UI check |
| task-205 | Web: admin showtimes list and edit mode of the showtime form (TC-30, TC-32) | chưa ai mở app xem | `tasks\task-205.md` § UI check |
| task-209 | Web: choose combos on the booking page (TC-51) | chưa ai mở app xem | `tasks\task-209.md` § UI check |
| task-211 | Web: admin dashboard page (TC-60) | chưa ai mở app xem | `tasks\task-211.md` § UI check |

## After execution / merge
- [ ] Write guard re-locked (e.g. grant file deleted), if any
- [ ] Host after-merge steps from Environment run
- [ ] Manual verification queue is empty, or the user has confirmed every open row

## Notes / open questions
- Quyết định của người dùng (2027-01-02): xóa bị chặn khi đã có booking, thay bằng ẩn; suất chỉ sửa được khi chưa có booking; combo gồm cả phía admin và phía khách mua; dashboard hiện vé và doanh thu, lọc theo ngày.
- Đã quyết thay người dùng (đổi được trước khi duyệt):
  - Đổi thời lượng phim bị chặn khi phim đã có suất, để giờ kết thúc của suất đã lưu không sai.
  - Xóa phim chưa có booking thì xóa luôn các suất của nó.
  - "Đã có booking" tính mọi trạng thái, kể cả Expired và Cancelled, vì bảng booking giữ khóa ngoại tới suất.
  - Combo chọn ở trang booking và gửi cùng lệnh thanh toán; không lưu trước, nên không có tranh chấp giữa đổi combo và thanh toán.
  - Giá combo chốt tại lúc thanh toán; admin đổi giá sau đó không ảnh hưởng vé đã bán.
  - Mỗi lần thanh toán tối đa 10 loại combo, mỗi loại tối đa 10 phần.
  - Seed 3 combo: Solo 79 000 ₫, Couple 109 000 ₫, Family 189 000 ₫.
  - Dashboard tính theo `PaidAt`; mặc định 30 ngày gần nhất; khoảng tối đa 366 ngày; tối đa 100 phim trong bảng.
  - Biểu đồ vẽ bằng CSS, không thêm thư viện.
- Ảnh combo chỉ là URL `https:` do admin nhập; không có upload file.
- Rủi ro: trên SQLite, transaction Serializable khóa cả DB. Đúng cho dev và test, nhưng không chứng minh được hành vi khóa của SQL Server (giống TC-35 của plan cinema-booking).
