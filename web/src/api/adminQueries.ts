import { queryOptions } from '@tanstack/react-query';
import { apiFetch } from './client';
import type { AdminMovieListItemDto, Paged } from './types';

// Several pages read ['admin-movies', page]; declared once so that one key always means one request.
export const ADMIN_MOVIES_PAGE_SIZE = 50;

export function adminMoviesQuery(page: number) {
  return queryOptions({
    queryKey: ['admin-movies', page],
    queryFn: ({ signal }) =>
      apiFetch<Paged<AdminMovieListItemDto>>(
        `/api/admin/movies?page=${page}&pageSize=${ADMIN_MOVIES_PAGE_SIZE}`,
        { signal },
      ),
  });
}
