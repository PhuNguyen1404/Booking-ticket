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

export interface AdminShowtimeDto {
  id: number;
  movieId: number;
  auditoriumId: number;
  startsAt: string;
  endsAt: string;
  basePriceVnd: number;
  seatCount: number;
}
