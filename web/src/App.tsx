import { BrowserRouter, Route, Routes } from 'react-router';
import { RequireAuth } from './auth/RequireAuth';
import { Layout } from './components/Layout';
import { AdminCombosPage } from './pages/AdminCombosPage';
import { AdminDashboardPage } from './pages/AdminDashboardPage';
import { AdminMovieFormPage } from './pages/AdminMovieFormPage';
import { AdminMoviesPage } from './pages/AdminMoviesPage';
import { AdminShowtimePage } from './pages/AdminShowtimePage';
import { AdminShowtimesPage } from './pages/AdminShowtimesPage';
import { BookingPage } from './pages/BookingPage';
import { LoginPage } from './pages/LoginPage';
import { MovieShowtimesPage } from './pages/MovieShowtimesPage';
import { MoviesPage } from './pages/MoviesPage';
import { MyBookingsPage } from './pages/MyBookingsPage';
import { NotFoundPage } from './pages/NotFoundPage';
import { RegisterPage } from './pages/RegisterPage';
import { SeatMapPage } from './pages/SeatMapPage';

export function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<Layout />}>
          <Route path="/" element={<MoviesPage />} />
          <Route path="/movies/:movieId" element={<MovieShowtimesPage />} />
          <Route path="/showtimes/:showtimeId" element={<SeatMapPage />} />
          <Route
            path="/bookings/:bookingId"
            element={
              <RequireAuth>
                <BookingPage />
              </RequireAuth>
            }
          />
          <Route
            path="/me/bookings"
            element={
              <RequireAuth>
                <MyBookingsPage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin"
            element={
              <RequireAuth role="Admin">
                <AdminDashboardPage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/movies"
            element={
              <RequireAuth role="Admin">
                <AdminMoviesPage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/movies/new"
            element={
              <RequireAuth role="Admin">
                <AdminMovieFormPage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/movies/:movieId/edit"
            element={
              <RequireAuth role="Admin">
                <AdminMovieFormPage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/showtimes"
            element={
              <RequireAuth role="Admin">
                <AdminShowtimesPage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/showtimes/new"
            element={
              <RequireAuth role="Admin">
                <AdminShowtimePage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/showtimes/:showtimeId/edit"
            element={
              <RequireAuth role="Admin">
                <AdminShowtimePage />
              </RequireAuth>
            }
          />
          <Route
            path="/admin/combos"
            element={
              <RequireAuth role="Admin">
                <AdminCombosPage />
              </RequireAuth>
            }
          />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}
