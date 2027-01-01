# Plan — Movie details (IMDb Top 10)

_Drafted: 2027-01-02 · Status: done_

## Summary
Thay 4 phim hư cấu trong dữ liệu mẫu bằng 10 phim đứng đầu IMDb Top 250, mỗi phim có tên tiếng Việt và tên gốc, năm,
thời lượng, nhãn tuổi, thể loại, đạo diễn, điểm IMDb, phần giới thiệu và dàn nhân vật/diễn viên (mô tả nhân vật tự viết
bằng tiếng Việt, không chép nội dung IMDb). Phần mô tả phim đổi thành object JSON (tagline, tóm tắt, chủ đề, điểm nổi bật) lưu trong một cột JSON.
Thêm API chi tiết phim và biến trang phim trên web thành trang giới thiệu đầy đủ, vẫn giữ danh sách suất chiếu.

## Environment
- Mode: single-repo
- Host root: C:/Coding/Booking ticket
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
| `src/Domain`, `src/Infrastructure` | field mới của `Movie`, bảng `MovieCastMembers`, migration, seed Top 10 | modify + new |
| `src/Application/Movies`, `src/Api` | `MovieDto` mở rộng, endpoint chi tiết | modify |
| `web/src` | trang giới thiệu phim, thẻ phim | modify |
| `docs/design-docs/erd.md` | bảng mới | modify |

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
- [x] DB seed mới có đúng 10 phim IMDb Top 10 với dàn diễn viên; không còn phim hư cấu.
- [x] GET `/api/movies/{id}` trả chi tiết phim kèm nhân vật/diễn viên; `description` là object JSON ở mọi API, web dùng đúng kiểu mới.
- [ ] Migration chuyển mô tả cũ sang JSON và chuyển ngược được (TC-116, chạy khi có SQL Server). _(test đã viết, bị Skip vì máy chưa có SQL Server)_
- [x] Trang `/movies/:id` hiện giới thiệu, nhân vật, diễn viên và suất chiếu; gate web xanh.
- [x] Không có nội dung chép từ IMDb ngoài dữ kiện; không có ảnh.

## Testcase gate
- [x] User has reviewed and agreed to `testcases.md`. **Execution must not start before this
      box is ticked.**

## Tasks
| id | title | repo | group | depends_on | model | risk | ui_verify | status |
|----|-------|------|-------|-----------|-------|------|-----------|--------|
| task-101 | Movie detail fields, cast table, migration and seed mapping | — | 1 | — | sonnet | high | none | done |
| task-102 | Top 10 IMDb seed data with Vietnamese synopses and characters | — | 1 | task-101 | sonnet | low | none | done |
| task-103 | Movie detail endpoint, JSON description DTO and web types | — | 1 | task-101 | sonnet | high | none | done |
| task-104 | Web movie detail page with cast and richer movie cards | — | 2 | task-103 | sonnet | low | none | done |

## Groups — each one is a shippable slice

### Group 1 — Dữ liệu phim chi tiết và API
- [x] Reachable: `GET /api/movies` có field mới, `GET /api/movies/{id}` trả chi tiết; seed tạo 10 phim khi DB rỗng.
- [x] Demonstrable: TC-101…TC-110 xanh; migration `AddMovieDetails` khớp model.

### Group 2 — Trang giới thiệu phim trên web
- [x] Reachable: `/movies/:movieId` trên `npm run dev`.
- [x] Demonstrable: TC-111…TC-114 bằng vitest; TC-115 theo UI check.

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
| task-104 | Web movie detail page with cast and richer movie cards (TC-115) | chưa ai mở app xem | `tasks\task-104.md` § UI check |

## After execution / merge
- [ ] Write guard re-locked (e.g. grant file deleted), if any
- [ ] Host after-merge steps from Environment run
- [ ] Manual verification queue is empty, or the user has confirmed every open row

## Notes / open questions
- Người dùng chọn: `description` thành object JSON ở mọi API (phá hợp đồng cũ có chủ ý; client duy nhất là web, sửa trong group 1).
- Đã quyết thay người dùng: `Title` là tên phát hành tiếng Việt, `OriginalTitle` là tên tiếng Anh; nhãn tuổi đổi sang hệ Việt
  Nam: R → `T18`, PG-13 → `T13`, Approved → `P`; điểm IMDb lấy theo bảng xếp hạng ngày 2027-01-02 (giá trị tĩnh, không tự cập nhật);
  mỗi phim 5–6 nhân vật chính; không có ảnh.
- DB dev hiện có (đã seed phim hư cấu) phải xóa `src/Api/cinemabooking.dev.db` để seed lại. DB SQL Server đã chạy migration giữ
  phim cũ; migration chỉ thêm cột nullable nên không mất dữ liệu.
- Nhánh: `feature/cinema-booking` đã merge; commit thiết kế lại giao diện `68c4f3b` chưa lên `main`. Plan này làm trên nền commit đó.
