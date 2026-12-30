import { Link, Outlet } from 'react-router';
import { BANK_NAME } from '@/core/config';
import '@/styles/fonts/fonts.css';
import styles from './AuthLayout.module.css';

/** Sign-in and sign-up: the landing page's colour field beside the form. */
export function AuthLayout() {
  return (
    <div className={styles.auth}>
      <aside className={styles.field} aria-label={BANK_NAME}>
        <Link to="/" className={styles.brand} rel="home">
          {BANK_NAME}
        </Link>
        <p className={styles.line}>
          Open an account online. Send money at home and abroad, with the exchange rate shown before
          you confirm.
        </p>
      </aside>
      <main className={styles.panel} id="main-content">
        <div className={styles.inner}>
          <Outlet />
        </div>
      </main>
    </div>
  );
}
