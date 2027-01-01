import { useMutation } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { errorMessage } from '../lib/errorMessages';
import { safeReturnTo } from '../lib/returnTo';
import styles from './AuthForm.module.css';

export function RegisterPage() {
  const { register } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [fullName, setFullName] = useState('');
  const mutation = useMutation({ mutationFn: () => register(email, password, fullName) });

  const apiError = mutation.error instanceof ApiError ? mutation.error : null;
  const emailTaken = apiError?.code === 'EMAIL_TAKEN';
  const emailError = emailTaken ? errorMessage(apiError) : apiError?.fieldErrors.email?.join(' ');
  const passwordError = apiError?.fieldErrors.password?.join(' ');
  const fullNameError = apiError?.fieldErrors.fullName?.join(' ');

  function submit(event: FormEvent) {
    event.preventDefault();
    // Passed to mutate, not to useMutation, so a user who already left the page is not pulled back.
    mutation.mutate(undefined, {
      onSuccess: () => navigate(safeReturnTo(searchParams.get('returnTo')), { replace: true }),
    });
  }

  return (
    <form className={styles.form} onSubmit={submit}>
      <h1>Đăng ký</h1>
      {mutation.isError && !emailTaken && (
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
          maxLength={256}
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          aria-invalid={emailError ? true : undefined}
          aria-describedby={emailError ? 'email-error' : undefined}
        />
        {emailError && (
          <p id="email-error" className={styles.error} role={emailTaken ? 'alert' : undefined}>
            {emailError}
          </p>
        )}
      </div>
      <div className={styles.field}>
        <label htmlFor="password">Mật khẩu</label>
        <input
          id="password"
          type="password"
          autoComplete="new-password"
          required
          minLength={8}
          maxLength={128}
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
      <div className={styles.field}>
        <label htmlFor="fullName">Họ tên</label>
        <input
          id="fullName"
          type="text"
          autoComplete="name"
          required
          maxLength={100}
          value={fullName}
          onChange={(event) => setFullName(event.target.value)}
          aria-invalid={fullNameError ? true : undefined}
          aria-describedby={fullNameError ? 'fullName-error' : undefined}
        />
        {fullNameError && (
          <p id="fullName-error" className={styles.error}>
            {fullNameError}
          </p>
        )}
      </div>
      <button type="submit" disabled={mutation.isPending}>
        Đăng ký
      </button>
    </form>
  );
}
