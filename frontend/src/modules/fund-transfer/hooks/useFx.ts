import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { fxApi, fxKeys, transferKeys } from '../api/transfersApi';
import type { FxRate } from '../types/transfer';

export function useFxRates() {
  return useQuery({
    queryKey: fxKeys.rates,
    queryFn: ({ signal }) => fxApi.rates(signal),
    staleTime: 30_000,
  });
}

/** Debounces a changing value (e.g. an amount being typed) so quotes are not requested per keystroke. */
export function useDebounced<T>(value: T, delayMs = 350): T {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delayMs);
    return () => clearTimeout(timer);
  }, [value, delayMs]);
  return debounced;
}

/** Live quote for a cross-currency amount. Disabled for same currency or invalid amounts. */
export function useFxQuote(from: string | undefined, to: string | undefined, amount: number) {
  const debouncedAmount = useDebounced(amount);
  const enabled = Boolean(from && to && from !== to && debouncedAmount > 0);
  return useQuery({
    queryKey: fxKeys.quote(from ?? '', to ?? '', debouncedAmount),
    queryFn: ({ signal }) => fxApi.quote(from!, to!, debouncedAmount, signal),
    enabled,
    staleTime: 15_000,
    retry: false,
  });
}

export function useSetFxRate() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ currency, unitsPerBase }: { currency: string; unitsPerBase: number }) =>
      fxApi.setRate(currency, unitsPerBase),
    onSuccess: (saved: FxRate) => {
      void queryClient.invalidateQueries({ queryKey: ['fx'] });
      return saved;
    },
  });
}

export function useManagedBanks() {
  return useQuery({
    queryKey: fxKeys.manageBanks,
    queryFn: ({ signal }) => fxApi.manageBanks(signal),
  });
}

export function useSavePartnerBank() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ code, name, isEnabled }: { code: string; name: string; isEnabled: boolean }) =>
      fxApi.saveBank(code, name, isEnabled),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: transferKeys.banks }),
  });
}
