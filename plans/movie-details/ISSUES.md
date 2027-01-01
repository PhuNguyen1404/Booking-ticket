# Issues — Movie details

## Group 1 · round 1

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I1 | should-fix | Group 1 đổi seed và thêm endpoint nhưng chỉ cập nhật `erd.md`; README còn ghi 4 phim, ARCHITECTURE thiếu `GET /api/movies/{id}` | F1 | `README.md`, `ARCHITECTURE.md` | sửa dòng dữ liệu mẫu và cột entry point Catalog | fixed |
| I2 | nit | Phép chuyển `MovieDescription` → `MovieDescriptionDto` viết hai lần (danh sách, chi tiết), sẽ lệch khi thêm thành phần | review note | `src/Application/Movies/MovieQueries.cs`, `MovieDescriptionDto.cs` | một hàm `MovieDescriptionDto.From(MovieDescription?)` dùng ở cả hai projection; TC-110 vẫn phải là 1 lệnh SQL | fixed |
| I3 | nit | Phim cũ qua migration có `tagline` rỗng, `themes`/`highlights` rỗng (không phải null); spec task-104 chỉ nói tới null | review note | `plans/movie-details/tasks/task-104.md` | dặn coi chuỗi rỗng/danh sách rỗng như không có, thêm vào DoD và test | fixed |
| I4 | nit | Fixture `MOVIE` của test admin thiếu 3 field mới của hợp đồng | review note | `web/src/pages/AdminShowtimePage.test.tsx` | thêm `originalTitle`, `releaseYear`, `imdbRating` (null) | fixed |
| — | left | `Down` dùng `JSON_VALUE` (cắt 4000 ký tự); mô tả cũ đã là JSON hợp lệ không được chuyển; TC-116 và cách SQL Server dịch projection JSON chưa chạy thật | notes | migration `AddMovieDetails` | chưa thể xảy ra với dữ liệu hiện có / cần SQL Server; ghi trong báo cáo | left |

## Group 2 · round 1

| id | severity | root cause | seen as | where | fix | status |
|---|---|---|---|---|---|---|
| I5 | must-fix | Plan không giao file test cho `MoviesPage` → TC-114 (năm, `IMDb 9.3`, tagline trên thẻ, và ẩn khi thiếu) không có test tự động | F1 | `web/src/pages/MoviesPage.test.tsx` (mới) | test một trang 2 phim: phim đủ dữ liệu hiện `1994`, `IMDb 9.3`, tagline; phim thiếu (`imdbRating`, `releaseYear`, `description` null) không có chữ `IMDb` hay tagline | fixed |
| I6 | nit | `themes`/`highlights` lọc bằng `filter(Boolean)` nên mục chỉ có khoảng trắng vẫn hiện nhãn/dòng rỗng (synopsis đã dùng `trim`) | review note | `web/src/pages/MovieShowtimesPage.tsx` | lọc bằng `text.trim()` như synopsis; thêm vào test chuỗi rỗng | fixed |
| I7 | nit | Thẻ phim vẫn ghi `Xem suất chiếu →` dù giờ mở trang giới thiệu | review note | `web/src/pages/MoviesPage.tsx` | đổi thành `Xem chi tiết →` | fixed |
| — | left | Chi tiết phim lỗi thì cả trang hiện ErrorState (spec yêu cầu); `ErrorState` trong mục suất chiếu thêm một `h2`; `.avatar` lặp với Layout | notes | — | đúng spec / chi tiết trình đọc màn hình / lặp CSS nhỏ; ghi trong báo cáo | left |
