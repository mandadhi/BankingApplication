import { useMatches } from 'react-router';
import type { RouteHandle } from '@/core/modules';

export interface Breadcrumb {
  readonly label: string;
  readonly url: string;
}

function handleOf(match: { handle: unknown }): RouteHandle {
  return (match.handle ?? {}) as RouteHandle;
}

/** Breadcrumbs from `handle.breadcrumb` on the active route chain. */
export function useBreadcrumbs(): Breadcrumb[] {
  const crumbs: Breadcrumb[] = [];
  for (const match of useMatches()) {
    const label = handleOf(match).breadcrumb;
    if (label && crumbs.at(-1)?.label !== label) {
      crumbs.push({ label, url: match.pathname });
    }
  }
  return crumbs;
}

/** The deepest `handle.title` on the active route chain. */
export function useRouteTitle(): string | undefined {
  return useMatches()
    .map((match) => handleOf(match).title)
    .filter(Boolean)
    .at(-1);
}
