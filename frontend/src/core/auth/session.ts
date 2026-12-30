import { queryOptions, useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import { apiClient } from '../http/apiClient';
import { useAuth } from './useAuth';

/** Response of GET /api/v1/me: the caller as the server sees it. */
export interface CurrentUser {
  readonly subjectId: string;
  readonly roles: readonly string[];
  readonly permissions: readonly string[];
  readonly scope: {
    readonly isGlobal: boolean;
    readonly customerId: string | null;
    readonly branchCodes: readonly string[];
  };
}

export const currentUserQuery = queryOptions({
  queryKey: ['session', 'current-user'],
  queryFn: ({ signal }) => apiClient.get<CurrentUser>('me', { signal }),
  staleTime: Infinity,
  retry: false,
});

/** The server's view of the signed-in user, loaded once per session. */
export function useCurrentUser() {
  const { isAuthenticated } = useAuth();
  return useQuery({ ...currentUserQuery, enabled: isAuthenticated });
}

/** Permissions granted by the server. Hides UI only: the API enforces every permission itself. */
export function usePermissions(): ReadonlySet<string> {
  const { data } = useCurrentUser();
  return useMemo(() => new Set(data?.permissions ?? []), [data]);
}
