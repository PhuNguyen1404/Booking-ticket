# System Context — Movie details (IMDb Top 10)

Thêm thông tin chi tiết cho phim (tên gốc, năm, đạo diễn, điểm IMDb, giới thiệu, nhân vật và diễn viên), thay 4 phim hư cấu
trong dữ liệu mẫu bằng Top 10 của IMDb Top 250, thêm API chi tiết phim và trang giới thiệu phim trên web.
Repo đã có hệ thống đặt vé chạy được (plan trước: `plans/cinema-booking/`). Mọi đường dẫn tính từ gốc repo.

## Affected repos / modules
| Repo or module | Role in this feature | Why (contract/impact) |
| --- | --- | --- |
| `src/Domain` | Thêm field vào `Movie`, entity mới `MovieCastMember` | Model |
| `src/Infrastructure` | Cấu hình EF, migration `AddMovieDetails`, dữ liệu seed Top 10 | Schema + seed |
| `src/Application/Movies`, `src/Api/Controllers/MoviesController.cs` | `MovieDto` thêm field, endpoint chi tiết | Hợp đồng HTTP (chỉ thêm, không đổi/xóa field cũ) |
| `web/src` | Kiểu DTO, trang phim thành trang giới thiệu, thẻ phim hiện năm + điểm | Tiêu thụ hợp đồng |
| `docs/design-docs/erd.md` | Thêm bảng `MovieCastMembers` | Tài liệu phải khớp schema |

## Contracts touched
JSON camelCase; field mới đều **nullable** (phim do admin tạo hoặc dữ liệu cũ có thể không có).
- **Đổi (phá hợp đồng cũ, có chủ ý):** `description` không còn là chuỗi mà là object
  `MovieDescription { tagline: string, synopsis: string, themes: string[], highlights: string[] } | null`, trong cả `MovieDto` và
  `MovieDetailDto`. `synopsis` có thể nhiều đoạn, ngăn cách bằng `\n\n`. Client duy nhất là web, được cập nhật trong **cùng group 1**.
- `MovieDto` (GET `/api/movies`) thêm: `originalTitle: string|null`, `releaseYear: number|null`, `imdbRating: number|null`.
- **Mới** GET `/api/movies/{id:int}` (anonymous) → 200 `MovieDetailDto`; phim không có → 404 `NOT_FOUND`:
  `{ id, title, originalTitle|null, releaseYear|null, description|null, genre, durationMinutes, ageRating, director|null, imdbRating|null, cast: CastMemberDto[] }`
  `CastMemberDto { actorName, characterName, characterDescription }`, sắp theo `BillingOrder` tăng dần.
- GET `/api/movies/{id}/showtimes` giữ nguyên.

## Shared names (import these, never declare them again)
| name | kind and exact shape | file | written by |
| --- | --- | --- | --- |
| `Movie` (thêm/đổi field) | `string? OriginalTitle` (200), `int? ReleaseYear`, `string? Director` (200), `decimal? ImdbRating` (precision 3, scale 1), `ICollection<MovieCastMember> Cast = []`; **`MovieDescription? Description`** thay cho `string? Description`. `Title` là tên tiếng Việt | `src/Domain/Entities/Movie.cs` | task-101 |
| `MovieDescription` | `sealed class`: `string Tagline { get; set; } = ""`, `string Synopsis { get; set; } = ""`, `List<string> Themes { get; set; } = []`, `List<string> Highlights { get; set; } = []`. Lưu thành **một cột JSON** `Description` qua `OwnsOne(m => m.Description, d => d.ToJson())` (tên thuộc tính JSON PascalCase như mặc định của EF) | `src/Domain/Entities/MovieDescription.cs` | task-101 |
| `MovieCastMember` | `sealed class`: `int Id`, `int MovieId`, `Movie Movie = null!`, `required string ActorName` (100), `required string CharacterName` (150), `required string CharacterDescription` (500), `int BillingOrder`. Unique `(MovieId, BillingOrder)`, FK Restrict | `src/Domain/Entities/MovieCastMember.cs` | task-101 |
| `IAppDbContext.MovieCastMembers` | `DbSet<MovieCastMember>` | `src/Application/Abstractions/IAppDbContext.cs` | task-101 |
| `TopMovies` | `internal static class TopMovies { public static IReadOnlyList<SeedMovie> All }`; `internal sealed record SeedMovie(string Title, string OriginalTitle, int ReleaseYear, int DurationMinutes, string AgeRating, string Genre, string Director, decimal ImdbRating, SeedDescription Description, IReadOnlyList<SeedCastMember> Cast)`; `internal sealed record SeedDescription(string Tagline, string Synopsis, IReadOnlyList<string> Themes, IReadOnlyList<string> Highlights)`; `internal sealed record SeedCastMember(string ActorName, string CharacterName, string CharacterDescription)` — thứ tự trong list là `BillingOrder` (bắt đầu 1) | `src/Infrastructure/Persistence/Seed/TopMovies.cs` | task-101 tạo record + list rỗng có 1 phim mẫu; task-102 điền đủ 10 phim |
| `MovieDescriptionDto` | `record MovieDescriptionDto(string Tagline, string Synopsis, IReadOnlyList<string> Themes, IReadOnlyList<string> Highlights)` | `src/Application/Movies/MovieDescriptionDto.cs` | task-103 |
| `MovieDetailDto`, `CastMemberDto` | record đúng § Contracts (`MovieDescriptionDto? Description`) | `src/Application/Movies/MovieDetailDto.cs` | task-103 |
| `IMovieQueries.GetAsync` | `Task<MovieDetailDto> GetAsync(int movieId, CancellationToken ct)`; không có → `AppException(ErrorCodes.NotFound, "Movie not found.")` | `src/Application/Movies/IMovieQueries.cs` | task-103 |
| web types | `MovieDescription`; `MovieDto.description: MovieDescription \| null` + 3 field nullable mới; `MovieDetailDto`, `CastMemberDto` đúng § Contracts | `web/src/api/types.ts` | task-103 |
| web query key | `['movie', movieId]` (movieId là `number`) cho GET `/api/movies/{id}` | — | task-104 |

## Per repo: Booking-ticket (single repo)
- Conventions (đã có từ plan trước, vẫn áp dụng):
  - Domain không có attribute EF; cấu hình bằng `IEntityTypeConfiguration<T>` trong `src/Infrastructure/Persistence/Configurations/`, `internal sealed`.
  - Đọc dữ liệu: `AsNoTracking()` + `Select` ra DTO trong query. Controller mỏng, route chữ thường.
  - Service Application: `sealed class XService : IX, IApplicationService` (tự đăng ký). `MovieQueries` đã tồn tại — thêm method, không tạo service mới.
  - Lỗi dự kiến: `AppException(ErrorCodes.X, "english message")` → ProblemDetails.
  - Giờ chỉ qua `TimeProvider`; không `DateTime.Now`.
  - Không sửa migration đã tạo; đổi model thì tạo migration mới.
  - Web: CSS module cạnh file, chỉ dùng token trong `web/src/index.css` (không viết cứng màu/px lẻ); class dùng chung: `card`, `badge`, `muted`, `notice notice-error|success|warning`, `btn-secondary`, `btn-danger`, `narrow`, `visually-hidden`.
  - Web: số trong query key là `number`; lỗi 404 đi qua `<ErrorState>` sẽ tự hiện `NotFoundState`.
- When something fails: như plan trước — 404 `NOT_FOUND` cho phim không có; lỗi lạ 500 không lộ chi tiết. Trên web: `<Loading />`, `<ErrorState error onRetry />`.
- Commands (gốc repo):
  - build `dotnet build --nologo` · format `dotnet format --verify-no-changes` · test `dotnet test --nologo`
  - một lớp test `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.<Folder>.<Class>"`
  - migration mới `dotnet tool run dotnet-ef migrations add <Name> --project src/Infrastructure --startup-project src/Infrastructure --output-dir Persistence/Migrations`
  - migration khớp model `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/Infrastructure --startup-project src/Infrastructure`
  - web (trong `web/`): `npm run typecheck` · `npm run lint` · `npx vitest run <file>` · `npm run build`
- Dev DB: SQLite `src/Api/cinemabooking.dev.db` dùng `EnsureCreated` và seeder bỏ qua danh mục nếu đã có phim → muốn thấy phim mới phải xóa file DB (đã ghi trong `docs/getting-started.md`).

## Content rules (dữ liệu phim)
- Chỉ dùng **dữ kiện**: tên, tên gốc, năm, thời lượng, nhãn tuổi, thể loại, đạo diễn, điểm IMDb, tên diễn viên, tên nhân vật.
- Mỗi phim: `tagline` 1 câu (≤ 160 ký tự); `synopsis` 2–3 đoạn (tổng ≤ 2000 ký tự); `themes` 3–5 từ/cụm từ ngắn (≤ 30 ký tự mỗi mục, chữ thường); `highlights` 3–4 câu ngắn "vì sao nên xem" (≤ 160 ký tự mỗi câu).
- Phần giới thiệu phim và mô tả nhân vật **tự viết bằng tiếng Việt**, không dịch hay chép tóm tắt của IMDb/Wikipedia; không tiết lộ kết thúc.
- Không thêm ảnh, poster hay link tới ảnh.

## Review standards
- BE-23/BE-24: migration `AddMovieDetails` thêm cột nullable, bảng mới, và đổi cột `Description` sang JSON **kèm chuyển dữ liệu cũ** (chuỗi cũ thành `Synopsis`); có `Down` chuyển ngược; không đổi `InitialCreate`; model khớp migration.
- BE-25/C-23: `description` đổi kiểu — mọi chỗ dùng (`MovieDto`, web `types.ts`, test) cập nhật trong **group 1**; các field khác chỉ thêm.
- BE-19/BE-22: chi tiết phim lấy cast trong **một** query (projection), không N+1.
- C-19: `ImdbRating` là `decimal` (3,1), không dùng `double`.
- C-16: web hiển thị được khi `description`, `originalTitle`, `releaseYear`, `director`, `imdbRating` là null, khi `themes`/`highlights` rỗng và khi `cast` rỗng.
- WEB-15/WEB-17: trang chi tiết có loading/lỗi/404; danh sách diễn viên là list có heading, không chỉ dựa vào màu.

## Constraints / do-not-break
- Không đổi hành vi đặt vé, thanh toán, hủy vé; không đổi `GET /api/movies/{id}/showtimes`.
- Không thêm thư viện mới.
- Tất cả 10 phim phải xếp được vào lịch seed hiện có (suất 10:00, 14:00, 19:00 giờ VN): phim dài nhất 202 phút + 15 phút dọn phòng = 217 phút < 240 phút giữa 10:00 và 14:00.

## Lessons learned
- Mọi file văn bản dùng LF và có dòng trống cuối (`.gitattributes eol=lf` + `.editorconfig`); chạy `dotnet format whitespace` trước khi báo xong nếu đã sửa file .cs.
- Attribute validation trên request `record` đặt ở tham số constructor, không dùng target `property:`.
- Id số trong query key của web luôn là `number`; lệch kiểu thì invalidate không khớp.
- `useAuth().status` phân biệt `anonymous` (server trả 401) với `unknown` (chưa hỏi được `/me`).
