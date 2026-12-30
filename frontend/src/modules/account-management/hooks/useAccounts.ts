import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { LIVE_REFRESH_MS } from '@/core/query';
import { accountKeys, accountsApi } from '../api/accountsApi';
import type { AccountApplication, AccountListFilter } from '../types/account';

/** Accounts in the caller's scope, as decided by the API. `live` keeps the list fresh while it is on screen. */
export function useAccounts(
  filter: AccountListFilter,
  options: { live?: boolean; enabled?: boolean } = {},
) {
  return useQuery({
    queryKey: accountKeys.list(filter),
    queryFn: ({ signal }) => accountsApi.list(filter, signal),
    placeholderData: keepPreviousData,
    refetchInterval: options.live ? LIVE_REFRESH_MS : false,
    enabled: options.enabled !== false,
  });
}

export function useAccount(accountId: string | undefined) {
  return useQuery({
    queryKey: accountKeys.detail(accountId ?? ''),
    queryFn: ({ signal }) => accountsApi.get(accountId!, signal),
    enabled: Boolean(accountId),
  });
}

export function useAccountBalance(
  accountId: string | undefined,
  options: { enabled?: boolean } = {},
) {
  return useQuery({
    queryKey: accountKeys.balance(accountId ?? ''),
    queryFn: ({ signal }) => accountsApi.balance(accountId!, signal),
    enabled: Boolean(accountId) && options.enabled !== false,
  });
}

export function useAccountTypes() {
  return useQuery({
    queryKey: accountKeys.types,
    queryFn: ({ signal }) => accountsApi.types(signal),
    staleTime: 10 * 60_000,
  });
}

export function useApplyForAccount() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (application: AccountApplication) => accountsApi.apply(application),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.all }),
  });
}

/** Closure requests waiting for a decision in the manager's branches. */
export function usePendingClosures() {
  return useQuery({
    queryKey: accountKeys.closures,
    queryFn: ({ signal }) => accountsApi.closures(signal),
    refetchInterval: LIVE_REFRESH_MS,
  });
}

type ClosureStep = 'request' | 'withdraw' | 'approve' | 'decline';

/** The steps of closing an account: the customer requests or withdraws, a manager approves or declines. */
export function useAccountClosure(accountId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ step, reason = '' }: { step: ClosureStep; reason?: string }) => {
      switch (step) {
        case 'request':
          return accountsApi.requestClosure(accountId, reason);
        case 'withdraw':
          return accountsApi.withdrawClosure(accountId);
        case 'approve':
          return accountsApi.approveClosure(accountId);
        case 'decline':
          return accountsApi.declineClosure(accountId, reason);
      }
    },
    // A refusal usually means the account changed (someone else decided, money arrived), so refresh either way.
    onSettled: () => queryClient.invalidateQueries({ queryKey: accountKeys.all }),
  });
}

type LifecycleAction = 'approve' | 'reject' | 'freeze' | 'unfreeze';

/** Staff lifecycle actions on one account. */
export function useAccountLifecycle() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({
      accountId,
      action,
      reason,
    }: {
      accountId: string;
      action: LifecycleAction;
      reason?: string;
    }) => {
      switch (action) {
        case 'approve':
          return accountsApi.approve(accountId);
        case 'reject':
          return accountsApi.reject(accountId, reason ?? '');
        case 'freeze':
          return accountsApi.freeze(accountId, reason ?? '');
        case 'unfreeze':
          return accountsApi.unfreeze(accountId, reason ?? '');
      }
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: accountKeys.all }),
  });
}
