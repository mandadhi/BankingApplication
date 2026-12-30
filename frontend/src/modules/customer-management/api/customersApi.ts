import { ApiError, apiClient } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import type {
  ApplicationFilter,
  ApplicationStep,
  CustomerAccount,
  CustomerApplication,
  CustomerAuditEntry,
  CustomerDocument,
  CustomerKyc,
  CustomerListFilter,
  CustomerNotifications,
  CustomerProfile,
  CustomerRelationship,
  CustomerStatus,
  CustomerSummary,
  CustomerTransaction,
  PostalAddress,
  RegisterCustomerRequest,
  UpdateProfileRequest,
  UploadDocumentRequest,
} from '../types/customer';

/** Typed client for /api/v1/customers and the customer-* resources. */
export const customersApi = {
  /** The caller's own profile, or null when they have not filled it in yet. */
  async me(signal?: AbortSignal): Promise<CustomerProfile | null> {
    try {
      return await apiClient.get<CustomerProfile>('customers/me', { signal });
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) {
        return null;
      }
      throw error;
    }
  },
  updateMe: (request: UpdateProfileRequest) =>
    apiClient.put<CustomerProfile>('customers/me', { body: request }),
  notifications: (signal?: AbortSignal) =>
    apiClient.get<CustomerNotifications>('customers/me/notifications', { signal }),
  markNotificationsRead: (ids: readonly string[]) =>
    apiClient.post<void>('customers/me/notifications/read', { body: { ids } }),
  list: (filter: CustomerListFilter, signal?: AbortSignal) =>
    apiClient.get<PagedResult<CustomerSummary>>('customers', { params: { ...filter }, signal }),
  get: (customerId: string, signal?: AbortSignal) =>
    apiClient.get<CustomerProfile>(`customers/${customerId}`, { signal }),
  register: (request: RegisterCustomerRequest) =>
    apiClient.post<CustomerProfile>('customers', { body: request }),
  update: (customerId: string, request: UpdateProfileRequest) =>
    apiClient.put<CustomerProfile>(`customers/${customerId}`, { body: request }),
  setMailingAddress: (customerId: string, address: PostalAddress | null) =>
    address
      ? apiClient.put<CustomerProfile>(`customers/${customerId}/mailing-address`, { body: address })
      : apiClient.delete<CustomerProfile>(`customers/${customerId}/mailing-address`),
  changeStatus: (customerId: string, status: CustomerStatus, reason: string) =>
    apiClient.post<CustomerProfile>(`customers/${customerId}/status`, { body: { status, reason } }),

  accounts: (customerId: string, signal?: AbortSignal) =>
    apiClient.get<CustomerAccount[]>(`customers/${customerId}/accounts`, { signal }),
  transactions: (customerId: string, take: number, signal?: AbortSignal) =>
    apiClient.get<CustomerTransaction[]>(`customers/${customerId}/transactions`, {
      params: { take },
      signal,
    }),
  auditHistory: (customerId: string, page: number, signal?: AbortSignal) =>
    apiClient.get<PagedResult<CustomerAuditEntry>>(`customers/${customerId}/audit-history`, {
      params: { page, pageSize: 20 },
      signal,
    }),

  kyc: (customerId: string, signal?: AbortSignal) =>
    apiClient.get<CustomerKyc>(`customers/${customerId}/kyc`, { signal }),
  documents: (customerId: string, signal?: AbortSignal) =>
    apiClient.get<CustomerDocument[]>(`customers/${customerId}/documents`, { signal }),
  uploadDocument(customerId: string, request: UploadDocumentRequest) {
    const body = new FormData();
    body.set('type', request.type);
    if (request.documentNumber) {
      body.set('documentNumber', request.documentNumber);
    }
    if (request.expiresOn) {
      body.set('expiresOn', request.expiresOn);
    }
    body.set('file', request.file);
    return apiClient.post<CustomerDocument>(`customers/${customerId}/documents`, { body });
  },
  documentFile: (documentId: string) =>
    apiClient.getBlob(`customer-documents/${documentId}/content`),
  verifyDocument: (documentId: string) =>
    apiClient.post<CustomerDocument>(`customer-documents/${documentId}/verify`),
  rejectDocument: (documentId: string, reason: string) =>
    apiClient.post<CustomerDocument>(`customer-documents/${documentId}/reject`, {
      body: { reason },
    }),

  applications: (filter: ApplicationFilter, signal?: AbortSignal) =>
    apiClient.get<PagedResult<CustomerApplication>>('customer-applications', {
      params: { ...filter },
      signal,
    }),
  application: (applicationId: string, signal?: AbortSignal) =>
    apiClient.get<CustomerApplication>(`customer-applications/${applicationId}`, { signal }),
  /** `customerId` is null for customers applying for themselves. */
  submitApplication: (customerId: string | null, branchCode: string) =>
    apiClient.post<CustomerApplication>('customer-applications', {
      body: { customerId, branchCode },
    }),
  /** `text` is the note or reason for the steps that take one. */
  moveApplication: (applicationId: string, step: ApplicationStep, text?: string) =>
    apiClient.post<CustomerApplication>(`customer-applications/${applicationId}/${step}`, {
      body: stepBody(step, text),
    }),

  relationships: (customerId: string, signal?: AbortSignal) =>
    apiClient.get<CustomerRelationship[]>(`customers/${customerId}/relationships`, { signal }),
  addJointHolder: (customerId: string, accountId: string) =>
    apiClient.post<CustomerRelationship[]>(`customers/${customerId}/relationships`, {
      body: { accountId },
    }),
  endRelationship: (relationshipId: string, reason: string) =>
    apiClient.post<void>(`customer-relationships/${relationshipId}/end`, { body: { reason } }),
};

function stepBody(step: ApplicationStep, text: string | undefined) {
  switch (step) {
    case 'reject':
      return { reason: text };
    case 'request-information':
    case 'resubmit':
      return { note: text || null };
    default:
      return undefined;
  }
}

/** Every key but `notifications` starts with `customers`, so one invalidation refreshes all of them after a change. */
export const customerKeys = {
  all: ['customers'] as const,
  me: ['customers', 'me'] as const,
  notifications: ['notifications'] as const,
  list: (filter: CustomerListFilter) => ['customers', 'list', filter] as const,
  detail: (customerId: string) => ['customers', 'detail', customerId] as const,
  part: (customerId: string, part: string, ...rest: readonly unknown[]) =>
    ['customers', 'detail', customerId, part, ...rest] as const,
  applications: (filter: ApplicationFilter) => ['customers', 'applications', filter] as const,
  application: (applicationId: string) => ['customers', 'application', applicationId] as const,
};
