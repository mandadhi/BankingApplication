import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { transactionKeys, transactionsApi } from '../api/transactionsApi';
import type {
  FlowPeriod,
  MoneyOperation,
  MoneyRequest,
  TransactionListFilter,
  TransactionSubject,
} from '../types/transaction';

/** A transaction changes balances and statements, which other modules show. */
function useInvalidateMoney() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all(
      [transactionKeys.all, ['transfers'], ['accounts']].map((queryKey) =>
        queryClient.invalidateQueries({ queryKey }),
      ),
    );
}

export function useTransactions(filter: TransactionListFilter) {
  return useQuery({
    queryKey: transactionKeys.list(filter),
    queryFn: ({ signal }) => transactionsApi.list(filter, signal),
    placeholderData: keepPreviousData,
  });
}

export function useTransaction(transactionId: string) {
  return useQuery({
    queryKey: transactionKeys.detail(transactionId),
    queryFn: ({ signal }) => transactionsApi.get(transactionId, signal),
  });
}

export function useTransactionSummary(from: string, to: string) {
  return useQuery({
    queryKey: transactionKeys.summary(from, to),
    queryFn: ({ signal }) => transactionsApi.summary(from, to, signal),
    placeholderData: keepPreviousData,
  });
}

/** Credited and debited in the calendar period containing the UTC day `on`. */
export function useMoneyFlow(period: FlowPeriod, on: string, subject: TransactionSubject) {
  return useQuery({
    queryKey: transactionKeys.flow(period, on, subject),
    queryFn: ({ signal }) => transactionsApi.flow(period, on, subject, signal),
  });
}

export function useTransactionLimits() {
  return useQuery({
    queryKey: transactionKeys.limits,
    queryFn: ({ signal }) => transactionsApi.limits(signal),
  });
}

export function usePostMoney(operation: MoneyOperation) {
  const invalidate = useInvalidateMoney();
  return useMutation({
    mutationFn: ({ request, key }: { request: MoneyRequest; key: string }) =>
      transactionsApi.post(operation, request, key),
    // Refused transactions are recorded too, so refresh either way.
    onSettled: invalidate,
  });
}

export function useReverseTransaction(transactionId: string) {
  const invalidate = useInvalidateMoney();
  return useMutation({
    mutationFn: (reason: string) => transactionsApi.reverse(transactionId, reason),
    onSettled: invalidate,
  });
}

export function useChangeLimit() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (v: { type: string; currency: string; perTransaction: number; daily: number }) =>
      transactionsApi.changeLimit(v.type, v.currency, v.perTransaction, v.daily),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: transactionKeys.limits }),
  });
}
