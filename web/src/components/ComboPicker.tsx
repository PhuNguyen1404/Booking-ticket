import type { ComboDto } from '../api/types';
import { formatVnd } from '../lib/format';
import styles from './ComboPicker.module.css';

// The server accepts at most this many of one combo in a payment.
const MAX_QUANTITY = 10;

interface ComboPickerProps {
  combos: ComboDto[];
  quantities: Record<number, number>;
  onChange: (id: number, qty: number) => void;
  disabled: boolean;
}

export function ComboPicker({ combos, quantities, onChange, disabled }: ComboPickerProps) {
  return (
    <ul className={styles.list}>
      {combos.map((combo) => {
        const quantity = quantities[combo.id] ?? 0;

        return (
          <li key={combo.id} className={styles.row}>
            {combo.imageUrl?.startsWith('https://') && (
              <img className={styles.image} src={combo.imageUrl} alt={combo.name} width={64} height={64} />
            )}
            <div className={styles.info}>
              <span className={styles.name}>{combo.name}</span>
              {combo.description && <span className={styles.description}>{combo.description}</span>}
              <span className={styles.price}>{formatVnd(combo.priceVnd)}</span>
            </div>
            <div className={styles.stepper}>
              <button
                type="button"
                className={styles.step}
                aria-label={`Bớt ${combo.name}`}
                disabled={disabled || quantity <= 0}
                onClick={() => onChange(combo.id, quantity - 1)}
              >
                −
              </button>
              <span className={styles.quantity} aria-live="polite">
                {quantity}
              </span>
              <button
                type="button"
                className={styles.step}
                aria-label={`Thêm ${combo.name}`}
                disabled={disabled || quantity >= MAX_QUANTITY}
                onClick={() => onChange(combo.id, quantity + 1)}
              >
                +
              </button>
            </div>
          </li>
        );
      })}
    </ul>
  );
}
