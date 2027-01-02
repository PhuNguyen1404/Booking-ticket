# Requirements — Cinema Booking

Sixteen system requirements in English. Each one is a single sentence that a test or a manual check can confirm or refute.
Numbers (8 seats, 10 minutes, 30 minutes, 14 days, 60 minutes, 20 000 VND, 15 minutes, 10 combo types, 10 portions, 366 days) come from `SYSTEM-CONTEXT.md` and `PLAN.md`.

- **R1** A visitor can register with an email address that is unique regardless of letter case, and with a password of 8 to 128 characters; a duplicate email is rejected with `EMAIL_TAKEN` (409).
- **R2** A registered user who logs in with the correct email and password receives a JWT that expires 60 minutes after issue, and a wrong email or a wrong password both return `INVALID_CREDENTIALS` (401) with the same response.
- **R3** A visitor can list movies, and the showtimes of a movie show only those that start within the next 14 days, ordered by start time.
- **R4** A visitor can open the seat map of a showtime, where every seat is shown as `Available`, `Held` or `Booked`, and each Vip seat is priced at the base price plus 20 000 VND.
- **R5** A signed-in user can hold up to 8 seats of one showtime for 10 minutes ("A user can hold up to 8 seats for 10 minutes."), and a request for more than 8 seats is rejected with `VALIDATION_FAILED` (400).
- **R6** No two bookings can hold the same seat at the same time, and a request that loses the race for a seat receives `SEAT_UNAVAILABLE` (409) with the ids of the unavailable seats.
- **R7** A payment for a booking succeeds only if every seat of that booking is still linked to it and its hold has not yet expired; otherwise the payment is refused and the booking does not become `Paid`.
- **R8** A user can cancel a `Pending` booking at any time, and can cancel a `Paid` booking up to 30 minutes before the showtime starts with a full refund; after that cutoff the cancel is rejected with `CANCEL_WINDOW_CLOSED` (409).
- **R9** A `Pending` booking whose 10-minute hold has passed becomes `Expired`, and its seats become `Available` again so that other users can book them.
- **R10** Only an Admin can create a showtime; a showtime is rejected with `SHOWTIME_OVERLAP` (409) when it overlaps another showtime in the same auditorium including the 15-minute cleaning gap after it, and its seats are generated with the Vip price equal to the base price plus 20 000 VND.
- **R11** An Admin can create, edit and hide a movie, and can delete a movie only when none of its showtimes has a booking, where a delete blocked by a booking is rejected with `RESOURCE_IN_USE` (409) and changing the `DurationMinutes` of a movie that already has showtimes is also rejected with `RESOURCE_IN_USE` (409).
- **R12** An Admin can hide a showtime, and can edit or delete a showtime only while it has no booking, where an edit or a delete of a showtime with a booking is rejected with `RESOURCE_IN_USE` (409).
- **R13** A hidden movie or showtime is not shown to visitors and cannot have its seats held, so a booking request on a hidden showtime is rejected with `SHOWTIME_CLOSED` (409), while the bookings already made for it can still be viewed, paid and cancelled.
- **R14** An Admin can manage combos, and a customer chooses up to 10 combo types with up to 10 portions each when paying for a booking, where the combo price is fixed at payment and a hidden or missing combo is rejected with `COMBO_UNAVAILABLE` (409).
- **R15** A cancellation of a `Paid` booking refunds the ticket price and the combos paid with it in full.
- **R16** The movie sales report counts tickets and ticket and combo revenue per movie from `Paid` bookings by `PaidAt`, covering the last 30 days by default and at most 366 days, and a range where `from` is not before `to` or is longer than 366 days is rejected with `VALIDATION_FAILED` (400).
