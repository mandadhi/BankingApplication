import { useEffect } from 'react';
import { Outlet } from 'react-router';
import { BANK_NAME } from '@/core/config';
import { useRouteTitle } from '../router/useRouteHandles';
import { Toasts } from './Toasts/Toasts';

const APP_NAME = BANK_NAME;

/** Top of the route tree: document title, scroll reset and notifications for every page. */
export function RootLayout() {
  const title = useRouteTitle();

  useEffect(() => {
    document.title = title ? `${title} | ${APP_NAME}` : APP_NAME;
    window.scrollTo({ top: 0 });
  }, [title]);

  return (
    <>
      <Outlet />
      <Toasts />
    </>
  );
}
