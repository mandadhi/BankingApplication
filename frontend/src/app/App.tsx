import { RouterProvider } from 'react-router/dom';
import { AppProviders } from './providers/AppProviders';
import { router } from './router/router';

/** Root component: providers plus the router. Layouts are chosen by the route tree. */
export function App() {
  return (
    <AppProviders>
      <RouterProvider router={router} />
    </AppProviders>
  );
}
