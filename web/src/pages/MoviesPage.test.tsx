import { screen, within } from '@testing-library/react';
import { json, renderPage, stubApi } from '../test/renderPage';
import { MoviesPage } from './MoviesPage';

const MOVIES = 'GET /api/movies?page=1&pageSize=12';

const FULL = {
  id: 1,
  title: 'Nhà tù Shawshank',
  description: {
    tagline: 'Hy vọng là thứ không bức tường nào giam được.',
    synopsis: 'Đoạn một.',
    themes: ['hy vọng'],
    highlights: ['Diễn xuất lặng lẽ.'],
  },
  genre: 'Drama',
  durationMinutes: 142,
  ageRating: 'T18',
  originalTitle: 'The Shawshank Redemption',
  releaseYear: 1994,
  imdbRating: 9.3,
};

const BARE = {
  id: 2,
  title: 'Phim thiếu dữ liệu',
  description: null,
  genre: 'Drama',
  durationMinutes: 90,
  ageRating: 'P',
  originalTitle: null,
  releaseYear: null,
  imdbRating: null,
};

afterEach(() => {
  vi.unstubAllGlobals();
});

function card(title: string) {
  const item = screen.getByRole('link', { name: title }).closest('li');
  if (!item) throw new Error(`No card for ${title}`);
  return item;
}

describe('MoviesPage', () => {
  it('shows the year, the IMDb score and the tagline on a card, and leaves them out when missing (TC-114)', async () => {
    stubApi({
      'GET /api/auth/me': () => json(401, { status: 401, code: 'UNAUTHORIZED', retryable: false, title: 'x' }),
      [MOVIES]: () => json(200, { items: [FULL, BARE], page: 1, pageSize: 12, totalCount: 2 }),
    });
    renderPage('/', '/', <MoviesPage />);

    await screen.findByRole('link', { name: 'Nhà tù Shawshank' });

    const full = within(card('Nhà tù Shawshank'));
    expect(full.getByText('1994')).toBeInTheDocument();
    expect(full.getByText('IMDb 9.3')).toHaveClass('badge');
    expect(full.getByText('Hy vọng là thứ không bức tường nào giam được.')).toBeInTheDocument();

    const bare = card('Phim thiếu dữ liệu');
    expect(within(bare).queryByText(/IMDb/)).not.toBeInTheDocument();
    expect(bare.querySelectorAll('p:empty')).toHaveLength(0);
    // The meta line carries only the age rating, runtime and genre; nothing reads "null".
    expect(bare).not.toHaveTextContent('null');
    expect(within(bare).getByText('90 phút')).toBeInTheDocument();
  });
});
