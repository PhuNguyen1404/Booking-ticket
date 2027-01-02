import { ApiError } from '../api/client';

const MESSAGES = new Map<string, string>([
  ['SEAT_UNAVAILABLE', 'Một số ghế vừa có người giữ, vui lòng chọn lại'],
  ['INVALID_CREDENTIALS', 'Email hoặc mật khẩu không đúng'],
  ['EMAIL_TAKEN', 'Email đã được sử dụng'],
  ['BOOKING_EXPIRED', 'Đã hết thời gian giữ ghế'],
  ['BOOKING_NOT_PENDING', 'Vé không còn chờ thanh toán'],
  ['PAYMENT_DECLINED', 'Thanh toán bị từ chối, bạn có thể thử lại'],
  ['PAYMENT_PROVIDER_ERROR', 'Cổng thanh toán đang lỗi, vui lòng thử lại'],
  ['CANCEL_WINDOW_CLOSED', 'Đã quá hạn hủy vé (30 phút trước giờ chiếu)'],
  ['SHOWTIME_CLOSED', 'Suất chiếu không còn mở bán'],
  ['SHOWTIME_OVERLAP', 'Phòng đã có suất chiếu trong khung giờ này'],
  ['RESOURCE_IN_USE', 'Dữ liệu đã có người đặt vé nên không thể thay đổi hoặc xóa. Hãy ẩn thay vì xóa.'],
  ['COMBO_UNAVAILABLE', 'Combo đã thay đổi hoặc ngừng bán, vui lòng chọn lại.'],
  ['TOO_MANY_REQUESTS', 'Bạn thao tác quá nhanh, vui lòng thử lại sau'],
  ['NETWORK_ERROR', 'Không kết nối được máy chủ'],
  ['TIMEOUT', 'Máy chủ phản hồi quá lâu, vui lòng thử lại'],
  ['UNAUTHORIZED', 'Vui lòng đăng nhập'],
  ['FORBIDDEN', 'Bạn không có quyền truy cập'],
  ['NOT_FOUND', 'Không tìm thấy dữ liệu'],
  ['VALIDATION_FAILED', 'Dữ liệu không hợp lệ'],
]);

// For a situation the client notices itself, with the same words the server's code would get.
export function messageForCode(code: string): string {
  return MESSAGES.get(code) ?? 'Máy chủ gặp lỗi, vui lòng thử lại';
}

export function errorMessage(err: unknown): string {
  if (!(err instanceof ApiError)) return 'Đã có lỗi xảy ra';

  // INTERNAL_ERROR, HTTP_ERROR and codes this client does not know yet.
  return MESSAGES.get(err.code) ?? 'Máy chủ gặp lỗi, vui lòng thử lại';
}
