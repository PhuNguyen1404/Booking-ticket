// Mirrors the HTTP contract of the API. Times are ISO-8601 UTC strings, money is whole VND.

export type BookingStatus = 'Pending' | 'Paid' | 'Expired' | 'Cancelled';
export type SeatStatus = 'Available' | 'Held' | 'Booked';
export type SeatType = 'Standard' | 'Vip';

export interface UserDto {
  id: number;
  email: string;
  fullName: string;
  role: 'Customer' | 'Admin';
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface MovieDescription {
  tagline: string;
  synopsis: string;
  themes: string[];
  highlights: string[];
}

export interface MovieDto {
  id: number;
  title: string;
  description: MovieDescription | null;
  genre: string;
  durationMinutes: number;
  ageRating: string;
  originalTitle: string | null;
  releaseYear: number | null;
  imdbRating: number | null;
}

export interface CastMemberDto {
  actorName: string;
  characterName: string;
  characterDescription: string;
}

export interface MovieDetailDto {
  id: number;
  title: string;
  originalTitle: string | null;
  releaseYear: number | null;
  description: MovieDescription | null;
  genre: string;
  durationMinutes: number;
  ageRating: string;
  director: string | null;
  imdbRating: number | null;
  cast: CastMemberDto[];
}

export interface ShowtimeDto {
  id: number;
  movieId: number;
  auditoriumId: number;
  auditoriumName: string;
  startsAt: string;
  endsAt: string;
  basePriceVnd: number;
}

export interface SeatDto {
  seatId: number;
  row: string;
  number: number;
  type: SeatType;
  priceVnd: number;
  status: SeatStatus;
}

export interface SeatMapDto {
  showtimeId: number;
  movieTitle: string;
  auditoriumName: string;
  startsAt: string;
  seats: SeatDto[];
}

export interface BookingSeatDto {
  seatId: number;
  row: string;
  number: number;
  priceVnd: number;
}

export interface BookingDto {
  id: string;
  showtimeId: number;
  movieTitle: string;
  auditoriumName: string;
  startsAt: string;
  status: BookingStatus;
  expiresAt: string;
  totalVnd: number;
  createdAt: string;
  paidAt: string | null;
  cancelledAt: string | null;
  refundStatus: 'Pending' | 'Refunded' | null;
  seats: BookingSeatDto[];
  combos: BookingComboDto[];
}

export interface BookingComboDto {
  comboId: number;
  name: string;
  quantity: number;
  unitPriceVnd: number;
}

export interface BookingSummaryDto {
  id: string;
  movieTitle: string;
  startsAt: string;
  status: BookingStatus;
  totalVnd: number;
  seatCount: number;
  createdAt: string;
}

export interface AuditoriumDto {
  id: number;
  name: string;
  seatCount: number;
}

export interface AdminMovieListItemDto {
  id: number;
  title: string;
  genre: string;
  durationMinutes: number;
  ageRating: string;
  releaseYear: number | null;
  isActive: boolean;
  showtimeCount: number;
  bookingCount: number;
}

export interface AdminCastMemberDto {
  actorName: string;
  characterName: string;
  characterDescription: string;
}

export interface AdminMovieDetailDto {
  id: number;
  title: string;
  originalTitle: string | null;
  releaseYear: number | null;
  director: string | null;
  imdbRating: number | null;
  genre: string;
  durationMinutes: number;
  ageRating: string;
  isActive: boolean;
  description: MovieDescription | null;
  cast: AdminCastMemberDto[];
  showtimeCount: number;
  bookingCount: number;
}

export interface SaveMovieDescription {
  tagline: string | null;
  synopsis: string | null;
  themes: string[];
  highlights: string[];
}

export interface SaveCastMember {
  actorName: string;
  characterName: string;
  characterDescription: string | null;
}

export interface SaveMovieRequest {
  title: string;
  originalTitle: string | null;
  releaseYear: number | null;
  director: string | null;
  imdbRating: number | null;
  genre: string;
  durationMinutes: number;
  ageRating: string;
  description: SaveMovieDescription | null;
  cast: SaveCastMember[];
}

export interface AdminShowtimeListItemDto {
  id: number;
  movieId: number;
  movieTitle: string;
  auditoriumId: number;
  auditoriumName: string;
  startsAt: string;
  endsAt: string;
  basePriceVnd: number;
  isActive: boolean;
  movieIsActive: boolean;
  bookingCount: number;
  soldSeatCount: number;
}

export interface ComboDto {
  id: number;
  name: string;
  description: string | null;
  priceVnd: number;
  imageUrl: string | null;
}

export interface AdminComboDto {
  id: number;
  name: string;
  description: string | null;
  priceVnd: number;
  imageUrl: string | null;
  isActive: boolean;
  soldQuantity: number;
}

export interface SaveComboRequest {
  name: string;
  description: string | null;
  priceVnd: number;
  imageUrl: string | null;
}

export interface AdminShowtimeDto {
  id: number;
  movieId: number;
  auditoriumId: number;
  startsAt: string;
  endsAt: string;
  basePriceVnd: number;
  seatCount: number;
}

export interface MovieSalesTotalsDto {
  tickets: number;
  bookings: number;
  ticketRevenueVnd: number;
  comboRevenueVnd: number;
}

export interface MovieSalesDto {
  movieId: number;
  title: string;
  isActive: boolean;
  tickets: number;
  bookings: number;
  ticketRevenueVnd: number;
  comboRevenueVnd: number;
}

export interface MovieSalesReportDto {
  from: string;
  to: string;
  totals: MovieSalesTotalsDto;
  movies: MovieSalesDto[];
}
