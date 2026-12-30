import { cx } from '@/shared/lib/classNames';
import styles from './Stepper.module.css';

interface StepperProps {
  readonly steps: readonly string[];
  /** Zero-based index of the current step. */
  readonly current: number;
}

/** Progress through a multi-step form. */
export function Stepper({ steps, current }: StepperProps) {
  return (
    <ol className={styles.stepper} aria-label="Progress">
      {steps.map((step, index) => (
        <li
          key={step}
          className={cx(
            styles.step,
            index < current && styles.done,
            index === current && styles.current,
          )}
          aria-current={index === current ? 'step' : undefined}
        >
          <span className={styles.marker} aria-hidden="true">
            {index < current ? '✓' : index + 1}
          </span>
          <span>{step}</span>
        </li>
      ))}
    </ol>
  );
}
