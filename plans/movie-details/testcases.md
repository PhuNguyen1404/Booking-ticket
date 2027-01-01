# Testcases: Movie details (IMDb Top 10)

_Viết TRƯỚC khi code. Từng case phải được đồng ý trước khi bắt đầu._

## Cases

### Persistence & seed — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-101 | Seed Top 10 | DB rỗng, `Seed:Enabled=true` | `DatabaseInitializer.InitializeAsync` | Đúng 10 phim, không còn phim hư cấu nào (`Chuyến Tàu Cuối Cùng`…); mỗi phim có `OriginalTitle`, `ReleaseYear`, `Director`, `ImdbRating` và `Description` JSON với `Tagline`, `Synopsis` khác rỗng, 3–5 `Themes`, 3–4 `Highlights`, và ≥ 5 diễn viên với `BillingOrder` 1..n liên tục | commands |
| TC-102 | Seed idempotent | Đã seed một lần | Gọi lại `InitializeAsync` | Vẫn 10 phim, số dòng `MovieCastMembers` không đổi | commands |
| TC-103 | Lịch seed vừa với phim dài | DB rỗng | Seed | Mỗi phim có ít nhất 1 suất chiếu; không hai suất nào trong cùng phòng chồng giờ (tính cả 15 phút dọn phòng) | commands |
| TC-104 | Migration khớp model | Sau khi build | `dotnet-ef migrations has-pending-model-changes` | Không có thay đổi chờ; migration `AddMovieDetails` thêm cột nullable, bảng `MovieCastMembers`, đổi `Description` sang JSON | commands |
| TC-116 | Migration chuyển mô tả cũ | SQL Server (biến `CINEMABOOKING_TEST_SQLSERVER`; không có → Skip); DB migrate tới `InitialCreate`, có phim với `Description` = `Mô tả cũ` | Migrate tới bản mới nhất; rồi migrate ngược về `InitialCreate` | Sau khi lên: `Description.Synopsis` = `Mô tả cũ`, `Tagline` rỗng, `Themes`/`Highlights` rỗng. Sau khi xuống: cột là chuỗi `Mô tả cũ` | commands |
| TC-105 | Dữ kiện đúng | Sau seed | Đọc phim `The Shawshank Redemption` | `ReleaseYear` 1994, `DurationMinutes` 142, `Director` `Frank Darabont`, diễn viên đầu `Tim Robbins` vai `Andy Dufresne` | commands |

### API — integration
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-106 | Chi tiết phim | Seed | GET `/api/movies/{id}` của Shawshank | 200 đủ field § Contracts; `description` là object có `tagline`, `synopsis`, `themes`, `highlights`; `cast` sắp theo thứ tự vai, phần tử đầu `Tim Robbins` / `Andy Dufresne`; `imdbRating` 9.3 | commands |
| TC-107 | Phim không có | — | GET `/api/movies/999999` | 404 `NOT_FOUND` ProblemDetails | commands |
| TC-108 | Phim thiếu thông tin chi tiết | Phim tạo trực tiếp qua DbContext chỉ có field bắt buộc, không cast | GET `/api/movies/{id}` | 200, `description` và các field mới là `null`, `cast` là `[]` | commands |
| TC-109 | Danh sách phim có field mới | Seed | GET `/api/movies?pageSize=2` | `totalCount` 10; mỗi item có `originalTitle`, `releaseYear`, `imdbRating` và `description` dạng object | commands |
| TC-110 | Chi tiết phim một query | Seed | GET chi tiết (đếm lệnh SQL qua interceptor hoặc log) | Cast lấy cùng phim, không có truy vấn riêng cho từng diễn viên | commands |

### Web — unit (vitest) / UI
| # | Scenario | Precondition | Input / action | Expected result | Verified by |
| --- | --- | --- | --- | --- | --- |
| TC-111 | Trang giới thiệu phim | API trả chi tiết + suất chiếu | Mở `/movies/1` | Thấy tên phim, tagline dưới tên, tên gốc và năm, đạo diễn, điểm IMDb, phần `Giới thiệu` (mỗi đoạn synopsis là một `<p>`), nhãn chủ đề, mục `Điểm nổi bật` (danh sách), mục `Nhân vật & diễn viên` liệt kê từng nhân vật + diễn viên + mô tả, rồi mục `Suất chiếu` | commands |
| TC-112 | Phim thiếu dữ liệu | Chi tiết có `description` và field mới null, `cast` rỗng | Mở trang | Không hiện dòng trống hay `null`; không có mục `Giới thiệu`/`Điểm nổi bật` rỗng; mục nhân vật hiện `Chưa có thông tin diễn viên` | commands |
| TC-113 | Phim không tồn tại / lỗi | API chi tiết trả 404 / 500 | Mở trang | 404 → `Không tìm thấy dữ liệu`; 500 → `Không tải được dữ liệu` + **Thử lại** | commands |
| TC-114 | Thẻ phim có năm và điểm | Danh sách có `releaseYear`, `imdbRating` | Mở `/` | Thẻ hiện năm, `IMDb 9.3` và tagline; phim không có điểm hoặc không có mô tả thì không hiện phần đó | commands |
| TC-115 | Nhìn thật | API chạy với DB seed mới | Mở `/`, bấm `Nhà tù Shawshank`, cuộn xuống | Trang giới thiệu đủ mục, chữ rõ, bố cục không vỡ ở 375px và 1280px | UI |

## Failure sweep
| what | fails / times out | null, empty, malformed | twice, or out of order | user leaves / app backgrounds | limits & volume | retry / recovery |
| --- | --- | --- | --- | --- | --- | --- |
| Seed Top 10 | n/a — lỗi seed làm host dừng như trước | TC-101 | TC-102 | n/a | TC-103 | TC-102 |
| Migration `AddMovieDetails` | TC-104 | TC-108 (dữ liệu cũ có field null), TC-116 (chuyển mô tả cũ) | n/a — chạy một lần | n/a | n/a | TC-116 (`Down`) |
| GET `/api/movies/{id}` | TC-107 | TC-108 | n/a — chỉ đọc | n/a | TC-110 (một query) | TC-113 |
| GET `/api/movies` (field mới) | n/a — như trước | TC-108, TC-114 | n/a | n/a | TC-109 | n/a |
| Web trang giới thiệu | TC-113 | TC-112 | n/a — chỉ đọc | n/a — query hủy khi rời trang (React Query) | n/a — tối đa vài chục diễn viên | TC-113 |

## Definition of done
- [ ] Mọi case `commands` là test tự động, fail khi hành vi hỏng.
- [ ] Mọi case `UI` đã được chạy: bởi ui-verifier trên task được bật, hoặc bằng tay (PLAN.md § Manual verification queue).
