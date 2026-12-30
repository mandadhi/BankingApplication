import type { RouteObject } from 'react-router';
import type { NavigationItem } from '../navigation/navigation';

/** Route metadata read by the shell (breadcrumbs, document title). Set it on a route's `handle`. */
export interface RouteHandle {
  readonly breadcrumb?: string;
  readonly title?: string;
}

/**
 * The contract every business feature exports from `src/modules/<name>/index.ts`. The app composes features
 * from this description alone; it never reaches into a module's folders.
 */
export interface FeatureModule {
  /** Stable identifier, e.g. `account-management`. */
  readonly id: string;
  /** URL segment the module is mounted at, e.g. `accounts`. */
  readonly basePath: string;
  /** Breadcrumb label for the module root. */
  readonly breadcrumb: string;
  /** Permission required to enter any of the module's routes (checked by the shell, enforced by the API). */
  readonly permission?: string;
  readonly navigation: readonly NavigationItem[];
  /** Child routes under `basePath`. Use `lazy` so the module's pages stay out of the main bundle. */
  readonly routes: RouteObject[];
}

/** All navigation entries contributed by the given modules. */
export function collectNavigation(modules: readonly FeatureModule[]): NavigationItem[] {
  return modules.flatMap((m) => m.navigation);
}
