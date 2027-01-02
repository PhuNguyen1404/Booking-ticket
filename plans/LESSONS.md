# Lessons

- Booking-ticket, 2027-01-01: mọi file văn bản LF + dòng trống cuối (`.gitattributes eol=lf`, `.editorconfig`); Windows `core.autocrlf=true` sẽ làm gate `dotnet format` đỏ nếu thiếu `eol=lf`.
- Booking-ticket, 2027-01-01: attribute validation trên request `record` đặt ở tham số constructor, không dùng target `property:` (MVC ném lỗi).
- Booking-ticket, 2027-01-02: mọi lời gọi `IPaymentGateway` đi qua `PaymentGatewayCalls` (timeout theo `TimeProvider` + `WaitAsync`; refund sau khi đã có tiền không link với request).
- Booking-ticket, 2027-01-02: id số trong query key của web luôn là `number` (parse từ `useParams` bằng `parseId`), id Guid là string; lệch kiểu thì invalidate không khớp.
- Booking-ticket, 2027-01-02: `useAuth().status` phân biệt `anonymous` (server trả 401) với `unknown` (chưa hỏi được `/me`); đừng coi lỗi mạng là đã đăng xuất.
- Booking-ticket, 2027-01-02: mọi testcase `commands` phải có file test nằm trong `files` của một task; plan movie-details quên `MoviesPage.test.tsx` và review phải bắt lại.
- Booking-ticket, 2027-01-02: đổi seed (số phim) làm đỏ test ở task khác nếu test viết cứng số lượng; so với `TopMovies.All.Count` thay vì số cố định.
- Booking-ticket, 2027-01-02: thêm mã lỗi mới thì thêm dòng vào `ExpectedStatuses` trong `tests/Tests/Api/ErrorHandlingTests.cs` và đưa file này vào `files` của task.
- Booking-ticket, 2027-01-02: FK `Restrict` trên SQLite báo `SqliteExtendedErrorCode 1811` ("FOREIGN KEY constraint failed"), không phải 787; SQL Server là 547.
- Booking-ticket, 2027-01-02: dữ liệu mà bất biến dựa vào (thời lượng phim, phim/combo còn tồn tại và đang bán) phải đọc lại bên trong transaction ghi, không chỉ ở bước kiểm trước.
- Booking-ticket, 2027-01-02: query web dùng chung một key ở nhiều trang khai báo một lần (`web/src/api/adminQueries.ts`), không viết lại `queryFn` và `pageSize` ở từng trang.
