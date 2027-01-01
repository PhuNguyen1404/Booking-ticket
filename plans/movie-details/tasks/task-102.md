---
id: task-102
title: Top 10 IMDb seed data with Vietnamese synopses and characters
group: 1
depends_on: [task-101]
files:
  - src/Infrastructure/Persistence/Seed/TopMovies.cs
  - tests/Tests/Persistence/DatabaseInitializerTests.cs
model: sonnet
risk: low
ui_verify: none
status: done
---

## Objective
Điền đủ 10 phim đứng đầu IMDb Top 250 vào `TopMovies.All`: dữ kiện đúng như bảng dưới, phần giới thiệu và mô tả nhân vật
tự viết bằng tiếng Việt, theo cấu trúc JSON `SeedDescription` (tagline, synopsis, themes, highlights).

## Definition of Done
- [x] `TopMovies.All` có đúng 10 phim theo thứ tự bảng dưới; phim 1 (Shawshank) giữ như task-101 đã viết (chỉ sửa nếu sai dữ kiện).
- [x] Mọi dữ kiện (tên, tên gốc, năm, thời lượng, nhãn tuổi, thể loại, đạo diễn, điểm, diễn viên, tên nhân vật) khớp bảng này từng ký tự.
- [x] Mỗi phim có `SeedDescription` đúng giới hạn ở SYSTEM-CONTEXT.md § Content rules: `Tagline` 1 câu ≤ 160 ký tự; `Synopsis` 2–3 đoạn ngăn bằng `\n\n`, tổng ≤ 2000; 3–5 `Themes` chữ thường ≤ 30 ký tự; 3–4 `Highlights` ≤ 160 ký tự. Mỗi `CharacterDescription` 1–2 câu ≤ 500. Tất cả tiếng Việt tự viết, không tiết lộ kết thúc, không dịch tóm tắt IMDb/Wikipedia.
- [x] `DatabaseInitializerTests` thêm: đúng 10 phim; mọi phim thỏa các giới hạn độ dài/số mục ở trên (kiểm bằng code, không bằng mắt); không phim nào có tên `Chuyến Tàu Cuối Cùng`, `Bầu Trời Thứ Bảy`, `Mèo Con Phiêu Lưu`, `Đêm Không Ngủ` (TC-101); Shawshank có 1994 / 142 / `Frank Darabont` / diễn viên đầu `Tim Robbins` vai `Andy Dufresne` (TC-105).

## Wiring
- Adds: dữ liệu. Không có call site mới — `DbSeeder` (task-101) đã đọc `TopMovies.All`.

## Context
Dữ kiện theo bảng IMDb Top 250 ngày 2027-01-02. Nhãn tuổi đã đổi sang hệ Việt Nam (R → `T18`, PG-13 → `T13`, Approved → `P`).
Điểm viết dạng literal decimal (`9.2m`).

| # | Title | OriginalTitle | Year | Min | Age | Genre | Director | IMDb |
|---|---|---|---|---|---|---|---|---|
| 1 | Nhà tù Shawshank | The Shawshank Redemption | 1994 | 142 | T18 | Drama | Frank Darabont | 9.3 |
| 2 | Bố già | The Godfather | 1972 | 175 | T18 | Crime | Francis Ford Coppola | 9.2 |
| 3 | Kỵ sĩ bóng đêm | The Dark Knight | 2008 | 152 | T13 | Action | Christopher Nolan | 9.1 |
| 4 | Bố già phần II | The Godfather Part II | 1974 | 202 | T18 | Crime | Francis Ford Coppola | 9.0 |
| 5 | Chúa tể những chiếc nhẫn: Sự trở về của nhà vua | The Lord of the Rings: The Return of the King | 2003 | 201 | T13 | Adventure | Peter Jackson | 9.0 |
| 6 | 12 người đàn ông giận dữ | 12 Angry Men | 1957 | 96 | P | Drama | Sidney Lumet | 9.0 |
| 7 | Bản danh sách của Schindler | Schindler's List | 1993 | 196 | T18 | History | Steven Spielberg | 9.0 |
| 8 | Chúa tể những chiếc nhẫn: Hiệp hội nhẫn thần | The Lord of the Rings: The Fellowship of the Ring | 2001 | 178 | T13 | Adventure | Peter Jackson | 8.9 |
| 9 | Chuyện tào lao | Pulp Fiction | 1994 | 154 | T18 | Crime | Quentin Tarantino | 8.8 |
| 10 | Chúa tể những chiếc nhẫn: Hai tòa tháp | The Lord of the Rings: The Two Towers | 2002 | 179 | T13 | Adventure | Peter Jackson | 8.8 |

Dàn diễn viên (theo thứ tự, `Diễn viên – Nhân vật`):
1. Tim Robbins – Andy Dufresne · Morgan Freeman – Ellis "Red" Redding · Bob Gunton – Warden Samuel Norton · William Sadler – Heywood · Clancy Brown – Captain Byron Hadley · James Whitmore – Brooks Hatlen
2. Marlon Brando – Vito Corleone · Al Pacino – Michael Corleone · James Caan – Sonny Corleone · Robert Duvall – Tom Hagen · Diane Keaton – Kay Adams · John Cazale – Fredo Corleone
3. Christian Bale – Bruce Wayne / Batman · Heath Ledger – Joker · Aaron Eckhart – Harvey Dent · Michael Caine – Alfred Pennyworth · Gary Oldman – James Gordon · Maggie Gyllenhaal – Rachel Dawes
4. Al Pacino – Michael Corleone · Robert De Niro – Vito Corleone (thời trẻ) · Robert Duvall – Tom Hagen · Diane Keaton – Kay Corleone · John Cazale – Fredo Corleone · Lee Strasberg – Hyman Roth
5. Elijah Wood – Frodo Baggins · Viggo Mortensen – Aragorn · Ian McKellen – Gandalf · Sean Astin – Samwise Gamgee · Andy Serkis – Gollum · Orlando Bloom – Legolas
6. Henry Fonda – Bồi thẩm viên số 8 · Lee J. Cobb – Bồi thẩm viên số 3 · E.G. Marshall – Bồi thẩm viên số 4 · Jack Warden – Bồi thẩm viên số 7 · Ed Begley – Bồi thẩm viên số 10 · Martin Balsam – Bồi thẩm viên số 1
7. Liam Neeson – Oskar Schindler · Ben Kingsley – Itzhak Stern · Ralph Fiennes – Amon Göth · Caroline Goodall – Emilie Schindler · Embeth Davidtz – Helen Hirsch
8. Elijah Wood – Frodo Baggins · Ian McKellen – Gandalf · Viggo Mortensen – Aragorn · Sean Astin – Samwise Gamgee · Sean Bean – Boromir · Cate Blanchett – Galadriel
9. John Travolta – Vincent Vega · Samuel L. Jackson – Jules Winnfield · Uma Thurman – Mia Wallace · Bruce Willis – Butch Coolidge · Ving Rhames – Marsellus Wallace · Tim Roth – Pumpkin
10. Elijah Wood – Frodo Baggins · Ian McKellen – Gandalf · Viggo Mortensen – Aragorn · Sean Astin – Samwise Gamgee · Andy Serkis – Gollum / Sméagol · Bernard Hill – Théoden

## Rules for this task
- SYSTEM-CONTEXT.md § Content rules. Không thêm diễn viên hay dữ kiện ngoài bảng. Chuỗi có dấu ngoặc kép dùng `\"` hoặc raw string.

## Constraints / Do NOT touch
- Chỉ hai file trong `files`. Không đổi record `SeedMovie`/`SeedCastMember` (task-101 sở hữu chữ ký).

## Self-check
- Ở gốc repo: `dotnet build --nologo`
- `dotnet test tests/Tests --nologo --filter "FullyQualifiedName~CinemaBooking.Tests.Persistence"`
