# Issues — Cinema Booking

## Group 1 · round 1

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I1 | must-fix | `.editorconfig` do `dotnet new` sinh không đặt `end_of_line` (dotnet format đòi CRLF trên Windows) và đặt `insert_final_newline = false`, trái với file LF có dòng trống cuối mà agent viết và với `.gitattributes` (`text=auto`, LF) | G1…G91 | `.editorconfig` | đặt `end_of_line = lf`, `insert_final_newline = true` cho `[*]`; chạy `dotnet format whitespace` một lần | open |
| I2 | should-fix | Test TC-8 chỉ kiểm cửa sổ thời gian và thứ tự, không kiểm suất thuộc đúng phim → bỏ điều kiện `MovieId` vẫn xanh | F1 | `tests/Tests/Api/MoviesEndpointsTests.cs` | assert mọi `movieId` bằng phim được hỏi; thêm suất của phim khác trong cửa sổ và ca biên đúng now+14d | fixed |
| I3 | nit | ERD thiếu quan hệ `Showtimes 1–n BookingSeats` dù FK có trong model | review note | `docs/design-docs/erd.md` | thêm đường quan hệ và một dòng giải thích | fixed |
| I4 | nit | `seat-hold.md` nói SaveChanges "để có Id", nhưng Id là Guid do ứng dụng sinh; lý do thật là FK `ShowtimeSeats.BookingId` cần dòng booking tồn tại trước | review note | `docs/design-docs/seat-hold.md` | sửa câu | fixed |
| I5 | nit | Dev SQLite dùng `EnsureCreated` và seed suất chiếu chỉ 3 ngày từ lần chạy đầu; README không nói cách làm mới DB | review note | `README.md` | thêm cách xóa `cinemabooking.dev.db` để tạo lại schema và suất chiếu | fixed |

## Group 1 · round 2

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I1 | must-fix | Round 1 chỉ sửa working tree: `.gitattributes` là `* text=auto` không có `eol`, máy có `core.autocrlf=true` → mọi checkout/clone trên Windows ghi CRLF, trái `end_of_line = lf` → gate `format` đỏ sau khi commit | re-review I1 | `.gitattributes` | cần người dùng cho phép sửa `.gitattributes` thành `* text=auto eol=lf` (SYSTEM-CONTEXT § Constraints đang cấm đụng file này) | fixed |
