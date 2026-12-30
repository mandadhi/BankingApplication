import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { apiClient } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import type { AuditEntry, AuditFilter, AuditSummary } from '../types/audit';

export function useAuditEntries(filter: AuditFilter) {
  return useQuery({
    queryKey: ['audit', 'entries', filter],
    queryFn: ({ signal }) =>
      apiClient.get<PagedResult<AuditEntry>>('audit/entries', { params: { ...filter }, signal }),
    placeholderData: keepPreviousData,
  });
}

export function useAuditSummary(from: string | null, to: string | null) {
  return useQuery({
    queryKey: ['audit', 'summary', from, to],
    queryFn: ({ signal }) =>
      apiClient.get<AuditSummary>('audit/summary', { params: { from, to }, signal }),
    placeholderData: keepPreviousData,
  });
}
