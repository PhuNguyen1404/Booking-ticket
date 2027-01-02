import { ApiError } from '../api/client';
import { errorMessage } from './errorMessages';

describe('errorMessage', () => {
  it('tells the user that the server took too long on TIMEOUT', () => {
    const error = new ApiError({ code: 'TIMEOUT', status: 0, retryable: true, message: 'Request timed out' });

    expect(errorMessage(error)).toBe('Máy chủ phản hồi quá lâu, vui lòng thử lại');
  });

  it('asks the user to choose again on COMBO_UNAVAILABLE', () => {
    const error = new ApiError({ code: 'COMBO_UNAVAILABLE', status: 409, retryable: false, message: 'Gone' });

    expect(errorMessage(error)).toBe('Combo đã thay đổi hoặc ngừng bán, vui lòng chọn lại.');
  });
});
