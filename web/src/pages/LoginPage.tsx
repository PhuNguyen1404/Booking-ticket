import { useMutation } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { errorMessage } from '../lib/errorMessages';
import { safeReturnTo } from '../lib/returnTo';
import styles from './AuthForm.module.css';

export function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const mutation = useMutation({ mutationFn: () => login(email, password) });

  const fieldErrors = mutation.error instanceof ApiError ? mutation.error.fieldErrors : {};
  const emailError = fieldErrors.email?.join(' ');
  const passwordError = fieldErrors.password?.join(' ');

  function submit(event: FormEvent) {
    event.preventDefault();
    // Passed to mutate, not to useMutation, so a user who already left the page is not pulled back.
    mutation.mutate(undefined, {
      onSuccess: () => navigate(safeReturnTo(searchParams.get('returnTo')), { replace: true }),
    });
  }

  return (
    <form className={styles.form} onSubmit={submit}>
      <h1>Đăng nhập</h1>
      {mutation.isError && (
        <p role="alert" className={styles.error}>
          {errorMessage(mutation.error)}
        </p>
      )}
      <div className={styles.field}>
        <label htmlFor="email">Email</label>
        <input
          id="email"
          type="email"
          autoComplete="email"
          required
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          aria-invalid={emailError ? true : undefined}
          aria-describedby={emailError ? 'email-error' : undefined}
        />
        {emailError && (
          <p id="email-error" className={styles.error}>
            {emailError}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="password">Mật khẩu</label>
        <input
          id="password"
          type="password"
          autoComplete="current-password"
          required
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          aria-invalid={passwordError ? true : undefined}
          aria-describedby={passwordError ? 'password-error' : undefined}
        />
        {passwordError && (
          <p id="password-error" className={styles.error}>
            {passwordError}
          </p>
        )}
      </div>
      <button type="submit" disabled={mutation.isPending}>
        Đăng nhập
      </button>
    </form>
  );
}
