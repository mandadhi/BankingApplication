import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { LIVE_REFRESH_MS } from '@/core/query';
import { transferKeys, transfersApi } from '../api/transfersApi';
import type {
  CashRequest,
  CreateTransferRequest,
  Transfer,
  TransferListFilter,
} from '../types/transfer';

/** Money movements change balances: refresh transfers and every account view (balances live there). */
function useInvalidateMoney() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: transferKeys.all }),
      queryClient.invalidateQueries({ queryKey: ['accounts'] }),
    ]);
}

export function useTransfers(filter: TransferListFilter, options: { live?: boolean } = {}) {
  return useQuery({
    queryKey: transferKeys.list(filter),
    queryFn: ({ signal }) => transfersApi.list(filter, signal),
    placeholderData: keepPreviousData,
    refetchInterval: options.live ? LIVE_REFRESH_MS : false,
  });
}

/** A transfer just sent, refreshed until its outcome is final. */
export function useLiveTransfer(sent: Transfer) {
  return useQuery({
    queryKey: transferKeys.detail(sent.transferId),
    queryFn: ({ signal }) => transfersApi.get(sent.transferId, signal),
    initialData: sent,
    staleTime: Infinity,
    refetchInterval: ({ state }) =>
      state.data?.status === 'Processing' || state.data?.status === 'PendingReview' ? 2000 : false,
  });
}

export function usePartnerBanks() {
  return useQuery({
    queryKey: transferKeys.banks,
    queryFn: ({ signal }) => transfersApi.banks(signal),
    staleTime: 10 * 60_000,
  });
}

export function useLedgerEntries(accountId: string | undefined, page: number, pageSize = 20) {
  return useQuery({
    queryKey: transferKeys.entries(accountId ?? '', page),
    queryFn: ({ signal }) => transfersApi.entries(accountId!, page, pageSize, signal),
    enabled: Boolean(accountId),
    placeholderData: keepPreviousData,
  });
}

export function useCreateTransfer() {
  const invalidate = useInvalidateMoney();
  return useMutation({
    mutationFn: (request: CreateTransferRequest) => transfersApi.create(request),
    onSuccess: invalidate,
  });
}

export function useReviewTransfer() {
  const invalidate = useInvalidateMoney();
  return useMutation({
    mutationFn: ({ transferId, reason }: { transferId: string; reason?: string }) =>
      reason === undefined
        ? transfersApi.approve(transferId)
        : transfersApi.reject(transferId, reason),
    onSuccess: invalidate,
  });
}

export function useCashPosting() {
  const invalidate = useInvalidateMoney();
  return useMutation({
    mutationFn: ({ kind, request }: { kind: 'deposit' | 'withdrawal'; request: CashRequest }) =>
      kind === 'deposit' ? transfersApi.deposit(request) : transfersApi.withdraw(request),
    onSuccess: invalidate,
  });
}
