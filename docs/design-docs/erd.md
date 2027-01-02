# ERD — Cinema Booking

Sơ đồ quan hệ thực thể của 12 bảng: 9 bảng trong `SYSTEM-CONTEXT.md` § Schema, `MovieCastMembers`, `Combos` và `BookingCombos`. Tất cả khóa ngoại dùng `DeleteBehavior.Restrict`; thời gian là UTC; tiền là `bigint` VND.

```mermaid
erDiagram
    Users {
        int Id PK
        string Email UK "lưu lower-case, tối đa 256"
        string FullName "tối đa 100"
        string PasswordHash "tối đa 200"
        string Role "Customer | Admin, tối đa 20"
        datetime CreatedAt
    }
    Movies {
        int Id PK
        string Title "tối đa 200"
        string OriginalTitle "tối đa 200, nullable"
        int ReleaseYear "nullable"
        string Director "tối đa 200, nullable"
        decimal ImdbRating "decimal(3,1), nullable"
        string Description "JSON: Tagline, Synopsis, Themes, Highlights; nullable"
        string Genre "tối đa 50"
        int DurationMinutes
        string AgeRating "tối đa 10"
        bool IsActive "mặc định true; false = ẩn"
        datetime CreatedAt
    }
    MovieCastMembers {
        int Id PK
        int MovieId FK, UK "UK cùng BillingOrder"
        string ActorName "tối đa 100"
        string CharacterName "tối đa 150"
        string CharacterDescription "tối đa 500"
        int BillingOrder UK "UK cùng MovieId"
    }
    Auditoriums {
        int Id PK
        string Name UK "tối đa 50"
        datetime CreatedAt
    }
    Seats {
        int Id PK
        int AuditoriumId FK
        string Row "tối đa 2"
        int Number
        string Type "Standard | Vip, tối đa 20"
    }
    Showtimes {
        int Id PK
        int MovieId FK
        int AuditoriumId FK
        datetime StartsAt
        datetime EndsAt
        bigint BasePriceVnd
        bool IsActive "mặc định true; false = ẩn"
        datetime CreatedAt
    }
    Combos {
        int Id PK
        string Name UK "tối đa 100"
        string Description "tối đa 500, nullable"
        bigint PriceVnd
        string ImageUrl "tối đa 500, nullable"
        bool IsActive
        datetime CreatedAt
        datetime UpdatedAt
    }
    BookingCombos {
        guid BookingId PK, FK
        int ComboId PK, FK
        int Quantity "1 đến 10"
        bigint UnitPriceVnd
    }
    ShowtimeSeats {
        int ShowtimeId PK, FK
        int SeatId PK, FK
        bigint PriceVnd
        string Status "Available | Held | Booked, tối đa 20"
        guid BookingId FK "nullable"
        datetime HeldUntil "nullable"
    }
    Bookings {
        guid Id PK
        int UserId FK
        int ShowtimeId FK
        string Status "Pending | Paid | Expired | Cancelled, tối đa 20"
        bigint TotalVnd
        datetime ExpiresAt
        datetime CreatedAt
        datetime UpdatedAt
        datetime PaidAt "nullable"
        datetime CancelledAt "nullable"
    }
    BookingSeats {
        guid BookingId PK, FK
        int SeatId PK, FK
        int ShowtimeId FK
        bigint PriceVnd
    }
    Payments {
        guid Id PK
        guid BookingId FK
        bigint AmountVnd
        string Status "Declined | Succeeded | RefundPending | Refunded, tối đa 20"
        string ProviderReference "tối đa 100, nullable"
        datetime CreatedAt
        datetime UpdatedAt
    }

    Users ||--o{ Bookings : "đặt"
    Movies ||--o{ Showtimes : "được chiếu trong"
    Movies ||--o{ MovieCastMembers : "có dàn diễn viên"
    Auditoriums ||--o{ Seats : "có"
    Auditoriums ||--o{ Showtimes : "tổ chức"
    Showtimes ||--o{ ShowtimeSeats : "có trạng thái ghế"
    Seats ||--o{ ShowtimeSeats : "được bán dưới dạng"
    Bookings |o--o{ ShowtimeSeats : "đang giữ / đã bán (null khi trống)"
    Showtimes ||--o{ Bookings : "là suất của"
    Bookings ||--o{ BookingSeats : "lịch sử ghế"
    Seats ||--o{ BookingSeats : "được ghi trong"
    Showtimes ||--o{ BookingSeats : "thuộc suất"
    Bookings ||--o{ Payments : "có"
    Bookings ||--o{ BookingCombos : "mua kèm"
    Combos ||--o{ BookingCombos : "được bán trong"
```

## Giải thích quan hệ

1. **Users 1–n Bookings** (`Bookings.UserId` → `Users.Id`). Một người dùng có nhiều booking theo thời gian; mỗi booking thuộc đúng một người. Mọi truy vấn booking đều lọc theo `UserId` của người gọi.
2. **Movies 1–n Showtimes** (`Showtimes.MovieId` → `Movies.Id`). Một phim có nhiều suất chiếu; mỗi suất chiếu là suất của đúng một phim.
3. **Auditoriums 1–n Seats** (`Seats.AuditoriumId` → `Auditoriums.Id`). Mỗi phòng có sơ đồ ghế cố định; cặp `(AuditoriumId, Row, Number)` là duy nhất nên không có hai ghế trùng vị trí trong một phòng.
4. **Auditoriums 1–n Showtimes** (`Showtimes.AuditoriumId` → `Auditoriums.Id`). Một phòng tổ chức nhiều suất chiếu, nhưng các suất trong cùng phòng không được chồng giờ (kể cả 15 phút dọn phòng) — quy tắc này nằm ở tầng nghiệp vụ, không ở khóa ngoại.
5. **Showtimes 1–n ShowtimeSeats** (`ShowtimeSeats.ShowtimeId` → `Showtimes.Id`). Khi tạo suất chiếu, hệ thống sinh sẵn một dòng cho mỗi ghế của phòng, với trạng thái `Available`.
6. **Seats 1–n ShowtimeSeats** (`ShowtimeSeats.SeatId` → `Seats.Id`). Một ghế vật lý xuất hiện trong nhiều suất chiếu, mỗi suất có trạng thái riêng. `ShowtimeSeats` là bảng nối có trạng thái, khóa chính kép `(ShowtimeId, SeatId)` bảo đảm mỗi ghế chỉ có một dòng trạng thái trong một suất.
7. **Bookings 0..1–n ShowtimeSeats** (`ShowtimeSeats.BookingId` → `Bookings.Id`, nullable). Một booking đang giữ hoặc đã bán nhiều dòng `ShowtimeSeats`; một dòng `ShowtimeSeats` hoặc trống (`BookingId` = null) hoặc thuộc tối đa một booking. Khi ghế được nhả, cột này về null.
8. **Showtimes 1–n Bookings** (`Bookings.ShowtimeId` → `Showtimes.Id`). Mỗi booking đặt ghế cho đúng một suất chiếu; một suất có nhiều booking. Cột này không nằm trong danh sách quan hệ gốc của spec nhưng có trong schema nên được thể hiện ở đây.
9. **Bookings 1–n BookingSeats** (`BookingSeats.BookingId` → `Bookings.Id`). Mỗi booking có một bản ghi lịch sử cho từng ghế đã đặt, kèm giá tại thời điểm đặt. Bản ghi này không đổi khi ghế bị nhả và được người khác giữ lại.
10. **Seats 1–n BookingSeats** (`BookingSeats.SeatId` → `Seats.Id`). Một ghế có thể xuất hiện trong lịch sử của nhiều booking, qua nhiều suất chiếu.
11. **Bookings 1–n Payments** (`Payments.BookingId` → `Bookings.Id`). Một booking có thể có nhiều lần thanh toán (ví dụ thanh toán bị từ chối rồi thành công, hoặc giao dịch hoàn tiền); mỗi giao dịch thuộc đúng một booking.
12. **Showtimes 1–n BookingSeats** (`BookingSeats.ShowtimeId` → `Showtimes.Id`). Lưu suất chiếu ngay trên dòng lịch sử để truy vấn vé theo suất mà không cần đi qua `Bookings`; luôn bằng `Bookings.ShowtimeId` của booking đó.
13. **Movies 1–n MovieCastMembers** (`MovieCastMembers.MovieId` → `Movies.Id`). Mỗi dòng là một nhân vật của phim cùng diễn viên đóng vai đó; một phim có thể chưa có dòng nào. Cặp `(MovieId, BillingOrder)` là duy nhất và `BillingOrder` quyết định thứ tự hiển thị.
14. **Bookings 1–n BookingCombos** (`BookingCombos.BookingId` → `Bookings.Id`). Combo khách mua kèm trong lần thanh toán; khóa chính kép `(BookingId, ComboId)` nên mỗi loại combo chỉ có một dòng trong một booking. `UnitPriceVnd` là giá chốt tại lúc thanh toán, không đổi khi admin đổi giá sau đó.
15. **Combos 1–n BookingCombos** (`BookingCombos.ComboId` → `Combos.Id`). Một combo có thể nằm trong nhiều booking đã thanh toán. Khóa ngoại là `Restrict`, nên combo đã bán không xóa được; admin chỉ ẩn combo.

### Vì sao có cả ShowtimeSeats và BookingSeats

- `ShowtimeSeats` là **trạng thái hiện tại** của từng ghế trong từng suất: `Status`, `HeldUntil`, `BookingId`. Bảng này thay đổi liên tục khi giữ, nhả, bán ghế, và là nơi điều kiện `UPDATE` có điều kiện tranh chấp ghế.
- `BookingSeats` là **lịch sử bất biến** của booking: ghế nào, giá bao nhiêu, tại thời điểm đặt. Nếu chỉ dùng `ShowtimeSeats`, khi hết hạn và ghế được người khác giữ, booking cũ sẽ mất dấu mình đã đặt ghế nào và với giá nào, nên tổng tiền và lịch sử vé không còn đối chiếu được.
- Hai bảng tách nhau để mỗi bảng có một trách nhiệm: một bảng để tranh chấp, một bảng để ghi lại.
