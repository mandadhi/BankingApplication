import { useEffect } from 'react';
import { isRouteErrorResponse, Link, useRouteError } from 'react-router';
import { reportUnexpectedError } from './globalErrorListeners';

/** Rendered by the router when a route throws while loading or rendering. */
export function RouteErrorPage() {
  const error = useRouteError();
  const notFound = isRouteErrorResponse(error) && error.status === 404;

  useEffect(() => {
    if (!notFound) {
      reportUnexpectedError(error);
    }
  }, [error, notFound]);

  return (
    <main id="main-content" className="status-page">
      <h1>{notFound ? 'Page not found' : 'Something went wrong'}</h1>
      <p>
        {notFound
          ? 'The page you requested does not exist.'
          : 'This page failed to load. Reload the page or go back to the home page.'}
      </p>
      <Link to="/">Go to home</Link>
    </main>
  );
}
