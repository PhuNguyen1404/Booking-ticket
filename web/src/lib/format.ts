import type { BookingDto, BookingStatus } from '../api/types';

const vndFormat = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' });

const dateTimeFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});

const dateFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh',
  weekday: 'long',
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
});

const timeFormat = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});

const BOOKING_STATUS_LABELS: Record<BookingStatus, string> = {
  Pending: 'Chờ thanh toán',
  Paid: 'Đã thanh toán',
  Expired: 'Đã hết hạn',
  Cancelled: 'Đã hủy',
};

const REFUND_STATUS_LABELS: Record<NonNullable<BookingDto['refundStatus']>, string> = {
  Pending: 'Đang hoàn tiền',
  Refunded: 'Đã hoàn tiền',
};

export function formatVnd(amountVnd: number): string {
  return vndFormat.format(amountVnd);
}

// IMDb's own notation: one decimal and a dot, also for whole scores.
export function formatImdbRating(n: number): string {
  return n.toFixed(1);
}

function formatWith(format: Intl.DateTimeFormat, iso: string): string {
  const date = new Date(iso);
  // Intl throws on an invalid date, which would take the whole page down.
  return Number.isNaN(date.getTime()) ? iso : format.format(date);
}

export function formatDateTime(iso: string): string {
  return formatWith(dateTimeFormat, iso);
}

// Weekday and date in Vietnam time, for grouping by day.
export function formatDate(iso: string): string {
  return formatWith(dateFormat, iso);
}

// Hour and minute in Vietnam time, for a showtime listed under its day.
export function formatTime(iso: string): string {
  return formatWith(timeFormat, iso);
}

export function bookingStatusLabel(status: BookingStatus): string {
  return BOOKING_STATUS_LABELS[status];
}

export function refundStatusLabel(status: NonNullable<BookingDto['refundStatus']>): string {
  return REFUND_STATUS_LABELS[status];
}
