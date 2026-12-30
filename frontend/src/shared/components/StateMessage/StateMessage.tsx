import { cx } from '../../lib/classNames';
import styles from './StateMessage.module.css';

type StateMessageProps =
  | { readonly state: 'loading' | 'empty'; readonly message?: string }
  | { readonly state: 'error'; readonly message?: string; readonly onRetry: () => void };

/** Consistent loading (a skeleton), empty and error presentation with correct live-region semantics. */
export function StateMessage(props: StateMessageProps) {
  switch (props.state) {
    case 'loading':
      return (
        <div className={styles.skeleton} role="status" aria-live="polite">
          <span className="visually-hidden">{props.message ?? 'Loading…'}</span>
          <span className={styles.bar} />
          <span className={styles.bar} />
          <span className={styles.bar} />
        </div>
      );
    case 'empty':
      return (
        <div className={styles.state} role="status">
          {props.message ?? 'Nothing to show yet.'}
        </div>
      );
    case 'error':
      return (
        <div className={cx(styles.state, styles.error)} role="alert">
          <span>{props.message ?? 'Something went wrong.'}</span>
          <button type="button" className="button button--secondary" onClick={props.onRetry}>
            Try again
          </button>
        </div>
      );
  }
}
