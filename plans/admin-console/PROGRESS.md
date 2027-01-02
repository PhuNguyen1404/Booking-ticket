# Execution progress — Admin console (dashboard, quản lý phim, suất chiếu, combo)

_Plan: `C:\Coding\Booking ticket\plans\admin-console\PLAN.md` · Host root: `C:\Coding\Booking ticket` · Cadence: `by-group` · Started: 2027-01-02_



## Journal

| when | task | action | agent | note |
|---|---|---|---|---|
| 2027-01-02 13:06 | plan | approved | user | Mode: by-group · UI check: none · Git: none |

---

## HANDOFF — read this to continue

_Script tự viết lại sau mỗi lần đổi trạng thái — đừng sửa tay._

**Đang ở đâu** (2027-01-02 13:06)

- Nhóm đang chạy: 1 / 3
- Xong: không
- Đã viết code, nhóm chưa kiểm xong: không
- Đang làm dở / bị ngắt: không
- Chưa làm: task-201, task-202, task-203, task-204, task-205, task-206, task-207, task-208, task-209, task-210, task-211, task-212
- Bị chặn: không
- Chờ người kiểm tay: không
- Cách chạy đã chọn: Mode: by-group · UI check: none · Git: none (PLAN.md § Execution)

**Việc kế tiếp**

Làm tiếp: task-201 (Add movie and showtime visibility, RESOURCE_IN_USE and FK violation detection), task-202 (Admin movies API: list, detail, create, update, visibility, delete), task-203 (Admin showtimes API: list, update, visibility, delete). Tiêu chí hoàn thành nằm trong `## Definition of Done` của từng spec.

**File cần đọc (đường dẫn tuyệt đối)**

- `C:\Coding\Booking ticket\plans\admin-console\PLAN.md`
- `C:\Coding\Booking ticket\plans\admin-console\SYSTEM-CONTEXT.md`
- `C:\Coding\Booking ticket\plans\admin-console\testcases.md`
- `C:\Coding\Booking ticket\plans\admin-console\tasks\task-201.md`
- `C:\Coding\Booking ticket\plans\admin-console\tasks\task-202.md`
- `C:\Coding\Booking ticket\plans\admin-console\tasks\task-203.md`
- `C:\Coding\Booking ticket\plans\admin-console\tasks\task-204.md`
- `C:\Coding\Booking ticket\plans\admin-console\tasks\task-205.md`

Đường dẫn trong spec tính từ: `C:\Coding\Booking ticket`

**Lệnh kiểm tra**

- Trong `C:\Coding\Booking ticket`: `dotnet build --nologo -m:{workers}`
- Trong `C:\Coding\Booking ticket`: `dotnet format --verify-no-changes`
- Trong `C:\Coding\Booking ticket`: `dotnet test --nologo -m:{workers}`
- Trong `C:\Coding\Booking ticket`: `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
- Trong `C:\Coding\Booking ticket`: `npm --prefix web run typecheck`
- Trong `C:\Coding\Booking ticket`: `npm --prefix web run lint`
- Trong `C:\Coding\Booking ticket`: `npm --prefix web run test`
- Trong `C:\Coding\Booking ticket`: `npm --prefix web run build`

**Ai cũng làm tiếp được từ đây.** Khối này cùng các file ở trên là đủ, không cần công cụ của workflow hay cuộc hội thoại gốc: đọc spec của task kế tiếp, làm, chạy Self-check, đổi `status` ở bảng task trong PLAN.md và ở đầu spec, thêm một dòng nhật ký.
