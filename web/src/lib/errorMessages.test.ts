import { ApiError } from '../api/client';
import { errorMessage } from './errorMessages';

describe('errorMessage', () => {
  it('tells the user that the server took too long on TIMEOUT', () => {
    const error = new ApiError({ code: 'TIMEOUT', status: 0, retryable: true, message: 'Request timed out' });

    expect(errorMessage(error)).toBe('Máy chủ phản hồi quá lâu, vui lòng thử lại');
  });
});
