import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router';
import { ApiError, apiFetch } from '../api/client';
import type { AdminComboDto, Paged, SaveComboRequest } from '../api/types';
import { AdminNav } from '../components/AdminNav';
import { ErrorState, Loading } from '../components/QueryState';
import { errorMessage } from '../lib/errorMessages';
import { formatVnd } from '../lib/format';
import { parsePage } from '../lib/paging';
import styles from './AdminCombosPage.module.css';

const PAGE_SIZE = 50;

// id is null while a new combo is being typed.
interface FormValues {
  id: number | null;
  name: string;
  description: string;
  priceVnd: string;
  imageUrl: string;
}

const EMPTY_FORM: FormValues = { id: null, name: '', description: '', priceVnd: '', imageUrl: '' };

type FieldName = 'name' | 'description' | 'priceVnd' | 'imageUrl';
type LocalErrors = Partial<Record<FieldName, string>>;

interface ComboAction {
  kind: 'visibility' | 'delete';
  combo: AdminComboDto;
}

const optionalText = (value: string) => value.trim() || null;

export function AdminCombosPage() {
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const page = parsePage(searchParams.get('page'));
  const query = useQuery({
    queryKey: ['admin-combos', page],
    queryFn: ({ signal }) =>
      apiFetch<Paged<AdminComboDto>>(`/api/admin/combos?page=${page}&pageSize=${PAGE_SIZE}`, { signal }),
    placeholderData: keepPreviousData,
  });

  const [form, setForm] = useState<FormValues>(EMPTY_FORM);
  const [localErrors, setLocalErrors] = useState<LocalErrors>({});

  function refreshLists() {
    void queryClient.invalidateQueries({ queryKey: ['combos'] });
    // Returned so that the buttons stay locked until the rows are current again.
    return queryClient.invalidateQueries({ queryKey: ['admin-combos'] });
  }

  const save = useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: SaveComboRequest }) =>
      id === null
        ? apiFetch<AdminComboDto>('/api/admin/combos', { method: 'POST', body })
        : apiFetch<AdminComboDto>(`/api/admin/combos/${id}`, { method: 'PUT', body }),
    onSuccess: () => {
      setForm(EMPTY_FORM);
      return refreshLists();
    },
    // A 404 means the row on screen is gone; other failures leave the list as it is.
    onError: (error) => {
      if (error instanceof ApiError && error.status === 404) void refreshLists();
    },
  });

  function showInForm(values: FormValues) {
    setForm(values);
    setLocalErrors({});
    // The errors on screen belong to what was in the form before.
    save.reset();
  }

  const action = useMutation({
    mutationFn: ({ kind, combo }: ComboAction) =>
      kind === 'delete'
        ? apiFetch<void>(`/api/admin/combos/${combo.id}`, { method: 'DELETE' })
        : apiFetch<void>(`/api/admin/combos/${combo.id}/visibility`, {
            method: 'PUT',
            body: { isActive: !combo.isActive },
          }),
    onSuccess: (_data, { kind, combo }) => {
      // A deleted combo cannot be saved any more.
      if (kind === 'delete' && form.id === combo.id) showInForm(EMPTY_FORM);
    },
    // After a failure too: a 404 or 409 means the row on screen is out of date.
    onSettled: () => refreshLists(),
  });

  const busy = save.isPending || action.isPending;
  const serverErrors: Record<string, string[]> = save.error instanceof ApiError ? save.error.fieldErrors : {};

  function submit(event: FormEvent) {
    event.preventDefault();
    if (save.isPending) return;

    const errors: LocalErrors = {};
    if (!form.name.trim()) errors.name = 'Bắt buộc';
    if (!form.priceVnd) errors.priceVnd = 'Bắt buộc';
    setLocalErrors(errors);
    if (Object.keys(errors).length > 0) return;

    save.mutate({
      id: form.id,
      body: {
        name: form.name.trim(),
        description: optionalText(form.description),
        priceVnd: Number(form.priceVnd),
        imageUrl: optionalText(form.imageUrl),
      },
    });
  }

  function edit(combo: AdminComboDto) {
    showInForm({
      id: combo.id,
      name: combo.name,
      description: combo.description ?? '',
      priceVnd: String(combo.priceVnd),
      imageUrl: combo.imageUrl ?? '',
    });
  }

  function remove(combo: AdminComboDto) {
    if (!window.confirm(`Xóa combo "${combo.name}"?`)) return;
    action.mutate({ kind: 'delete', combo });
  }

  function field(name: FieldName, label: string, type: 'text' | 'number' = 'text') {
    const error = localErrors[name] ?? serverErrors[name]?.join(' ');
    return (
      <div className={styles.field}>
        <label htmlFor={name}>{label}</label>
        <input
          id={name}
          type={type}
          inputMode={type === 'number' ? 'numeric' : undefined}
          value={form[name]}
          onChange={(event) => {
            const { value } = event.target;
            setForm((current) => ({ ...current, [name]: value }));
          }}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? `${name}-error` : undefined}
        />
        {error && (
          <p id={`${name}-error`} className={styles.error}>
            {error}
          </p>
        )}
      </div>
    );
  }

  function content() {
    if (query.isPending) return <Loading />;
    if (!query.data) return <ErrorState error={query.error} onRetry={() => void query.refetch()} />;

    const { items, totalCount } = query.data;
    const pageCount = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

    return (
      <>
        {query.isError && <ErrorState error={query.error} onRetry={() => void query.refetch()} />}
        <div className={`card ${styles.tableCard}`}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th scope="col">Tên</th>
                <th scope="col">Mô tả</th>
                <th scope="col">Giá</th>
                <th scope="col">Đã bán</th>
                <th scope="col">Trạng thái</th>
                <th scope="col">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {items.length === 0 && (
                <tr>
                  <td colSpan={6}>Chưa có combo nào</td>
                </tr>
              )}
              {items.map((combo) => (
                <tr key={combo.id}>
                  <td className={styles.name}>{combo.name}</td>
                  <td className={styles.description}>
                    {combo.description}
                    {combo.imageUrl && <div className={styles.url}>{combo.imageUrl}</div>}
                  </td>
                  <td>{formatVnd(combo.priceVnd)}</td>
                  <td>{combo.soldQuantity}</td>
                  <td>{combo.isActive ? 'Đang bán' : 'Đang ẩn'}</td>
                  <td>
                    <div className={styles.actions}>
                      <button type="button" className="btn-secondary" disabled={busy} onClick={() => edit(combo)}>
                        Sửa
                      </button>
                      <button
                        type="button"
                        className="btn-secondary"
                        disabled={busy}
                        onClick={() => action.mutate({ kind: 'visibility', combo })}
                      >
                        {combo.isActive ? 'Ẩn' : 'Hiện'}
                      </button>
                      <button type="button" className="btn-danger" disabled={busy} onClick={() => remove(combo)}>
                        Xóa
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <nav aria-label="Phân trang" className={styles.pager}>
          {/* From a page past the end, "previous" goes straight to the last page that exists. */}
          {page > 1 && <Link to={`?page=${Math.min(page - 1, pageCount)}`}>Trang trước</Link>}
          <span>
            Trang {page} / {pageCount}
          </span>
          {page < pageCount && <Link to={`?page=${page + 1}`}>Trang sau</Link>}
        </nav>
      </>
    );
  }

  return (
    <>
      <AdminNav />
      <h1>Quản lý combo</h1>
      <form className={styles.form} onSubmit={submit} aria-label={form.id === null ? 'Thêm combo' : 'Sửa combo'}>
        {save.isError && (
          <p role="alert" className={styles.error}>
            {errorMessage(save.error)}
          </p>
        )}
        {field('name', 'Tên')}
        {field('description', 'Mô tả')}
        {field('priceVnd', 'Giá (VND)', 'number')}
        {field('imageUrl', 'Ảnh (URL https)')}
        <div className={styles.actions}>
          <button type="submit" disabled={save.isPending}>
            {form.id === null ? 'Thêm combo' : 'Lưu thay đổi'}
          </button>
          {form.id !== null && (
            <button
              type="button"
              className="btn-secondary"
              disabled={save.isPending}
              onClick={() => showInForm(EMPTY_FORM)}
            >
              Hủy
            </button>
          )}
        </div>
      </form>
      {action.isError && (
        <p role="alert" className="notice notice-error">
          {errorMessage(action.error)}
        </p>
      )}
      {content()}
    </>
  );
}
