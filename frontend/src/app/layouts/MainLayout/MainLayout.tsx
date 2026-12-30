import { useQueryClient } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router';
import {
  authStore,
  roleLabel,
  useCurrentUser,
  usePermissions,
  useSessionClaims,
} from '@/core/auth';
import { BANK_NAME } from '@/core/config';
import { activeNavigationPath, visibleNavigation, type NavigationItem } from '@/core/navigation';
import { cx } from '@/shared/lib/classNames';
import { useBreadcrumbs } from '../../router/useRouteHandles';
import styles from './MainLayout.module.css';
import { NotificationBell } from './NotificationBell/NotificationBell';

interface MainLayoutProps {
  /** Entries contributed by the registered feature modules. */
  readonly navigation: readonly NavigationItem[];
}

/** Authenticated application shell: sidebar, header with profile and notifications, breadcrumbs, content. */
export function MainLayout({ navigation }: MainLayoutProps) {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const claims = useSessionClaims();
  const { data: user } = useCurrentUser();
  const permissions = usePermissions();
  const breadcrumbs = useBreadcrumbs();
  const [sidebarOpen, setSidebarOpen] = useState(false);

  const visible = useMemo(
    () => visibleNavigation(navigation, permissions),
    [navigation, permissions],
  );
  const activePath = activeNavigationPath(visible, useLocation().pathname);
  const displayName = claims?.name ?? user?.subjectId ?? '';
  const initials = initialsOf(displayName);
  const closeSidebar = () => setSidebarOpen(false);

  const signOut = () => {
    authStore.signOut();
    // Nothing from this session may be shown to whoever signs in next on this device.
    queryClient.clear();
    void navigate('/', { replace: true });
  };

  return (
    <>
      <a className={styles.skipLink} href="#main-content">
        Skip to main content
      </a>

      <div className={cx(styles.shell, sidebarOpen && styles.sidebarOpen)}>
        <aside className={styles.sidebar} id="sidebar" aria-label="Primary">
          <div className={styles.brand}>
            <span className={styles.logo} aria-hidden="true">
              ◆
            </span>
            <span className={styles.brandText}>
              <span>{BANK_NAME}</span>
              <span className={styles.tagline}>{user ? roleLabel(user) : ''}</span>
            </span>
          </div>
          <nav>
            <ul className={styles.nav}>
              {visible.length === 0 && (
                <li className={styles.empty}>No modules available for your role.</li>
              )}
              {visible.map((item) => (
                <li key={item.path}>
                  <Link
                    to={item.path}
                    className={cx(item.path === activePath && styles.active)}
                    aria-current={item.path === activePath ? 'page' : undefined}
                    onClick={closeSidebar}
                  >
                    <span className={styles.icon} aria-hidden="true">
                      {item.icon}
                    </span>
                    {item.label}
                  </Link>
                </li>
              ))}
            </ul>
          </nav>
        </aside>

        <div className={styles.backdrop} onClick={closeSidebar} aria-hidden="true" />

        <div className={styles.workspace}>
          <header className={styles.header}>
            <button
              type="button"
              className={styles.menu}
              aria-controls="sidebar"
              aria-expanded={sidebarOpen}
              onClick={() => setSidebarOpen((open) => !open)}
            >
              <span aria-hidden="true">☰</span>
              <span className="visually-hidden">Toggle navigation</span>
            </button>

            <nav className={styles.breadcrumbs} aria-label="Breadcrumb">
              <ol>
                {breadcrumbs.map((crumb, index) => (
                  <li key={crumb.url}>
                    {index === breadcrumbs.length - 1 ? (
                      <span aria-current="page">{crumb.label}</span>
                    ) : (
                      <NavLink to={crumb.url} end>
                        {crumb.label}
                      </NavLink>
                    )}
                  </li>
                ))}
              </ol>
            </nav>

            <div className={styles.actions}>
              <NotificationBell />
              {user && (
                <div className={styles.profile}>
                  <span className={styles.avatar} aria-hidden="true">
                    {initials}
                  </span>
                  <span className={styles.details}>
                    <span className={styles.name}>{displayName}</span>
                    <span className={styles.role}>{roleLabel(user)}</span>
                  </span>
                </div>
              )}
              <button type="button" className="button button--secondary" onClick={signOut}>
                Sign out
              </button>
            </div>
          </header>

          <main id="main-content" className={styles.content} tabIndex={-1}>
            <Outlet />
          </main>
        </div>
      </div>
    </>
  );
}

/** `Priya Sharma` → `PS`; `dev-teller` → `TE`. */
function initialsOf(name: string): string {
  const words = name
    .replace(/^dev-/, '')
    .split(/[\s-]+/)
    .filter(Boolean);
  const letters = words.length > 1 ? words[0][0] + words[1][0] : (words[0] ?? '?').slice(0, 2);
  return letters.toUpperCase();
}
