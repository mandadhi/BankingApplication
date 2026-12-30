import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { customerKeys, customersApi } from '../api/customersApi';
import type {
  ApplicationFilter,
  ApplicationStep,
  CustomerListFilter,
  CustomerStatus,
  PostalAddress,
  RegisterCustomerRequest,
  UpdateProfileRequest,
  UploadDocumentRequest,
} from '../types/customer';

/** The signed-in customer's profile (null until they complete it). */
export function useMyProfile() {
  return useQuery({ queryKey: customerKeys.me, queryFn: ({ signal }) => customersApi.me(signal) });
}

export function useUpdateMyProfile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateProfileRequest) => customersApi.updateMe(request),
    onSuccess: (profile) => queryClient.setQueryData(customerKeys.me, profile),
  });
}

export function useCustomers(filter: CustomerListFilter) {
  return useQuery({
    queryKey: customerKeys.list(filter),
    queryFn: ({ signal }) => customersApi.list(filter, signal),
    placeholderData: keepPreviousData,
  });
}

export function useCustomer(customerId: string | undefined) {
  return useQuery({
    queryKey: customerKeys.detail(customerId ?? ''),
    queryFn: ({ signal }) => customersApi.get(customerId!, signal),
    enabled: Boolean(customerId),
  });
}

export function useCustomerAccounts(customerId: string) {
  return useQuery({
    queryKey: customerKeys.part(customerId, 'accounts'),
    queryFn: ({ signal }) => customersApi.accounts(customerId, signal),
  });
}

export function useCustomerTransactions(customerId: string, take = 5) {
  return useQuery({
    queryKey: customerKeys.part(customerId, 'transactions', take),
    queryFn: ({ signal }) => customersApi.transactions(customerId, take, signal),
  });
}

export function useCustomerKyc(customerId: string) {
  return useQuery({
    queryKey: customerKeys.part(customerId, 'kyc'),
    queryFn: ({ signal }) => customersApi.kyc(customerId, signal),
  });
}

export function useCustomerDocuments(customerId: string) {
  return useQuery({
    queryKey: customerKeys.part(customerId, 'documents'),
    queryFn: ({ signal }) => customersApi.documents(customerId, signal),
  });
}

export function useCustomerRelationships(customerId: string) {
  return useQuery({
    queryKey: customerKeys.part(customerId, 'relationships'),
    queryFn: ({ signal }) => customersApi.relationships(customerId, signal),
  });
}

export function useCustomerAuditHistory(customerId: string, page: number) {
  return useQuery({
    queryKey: customerKeys.part(customerId, 'audit', page),
    queryFn: ({ signal }) => customersApi.auditHistory(customerId, page, signal),
    placeholderData: keepPreviousData,
  });
}

export function useApplications(filter: ApplicationFilter) {
  return useQuery({
    queryKey: customerKeys.applications(filter),
    queryFn: ({ signal }) => customersApi.applications(filter, signal),
    placeholderData: keepPreviousData,
  });
}

export function useApplication(applicationId: string | undefined) {
  return useQuery({
    queryKey: customerKeys.application(applicationId ?? ''),
    queryFn: ({ signal }) => customersApi.application(applicationId!, signal),
    enabled: Boolean(applicationId),
  });
}

/** A change to a customer. Reloads everything about customers afterwards: most changes show up in several places. */
function useCustomerMutation<TVariables, TResult>(
  run: (variables: TVariables) => Promise<TResult>,
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: run,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: customerKeys.all }),
  });
}

export const useRegisterCustomer = () =>
  useCustomerMutation((request: RegisterCustomerRequest) => customersApi.register(request));

export const useUpdateCustomer = (customerId: string) =>
  useCustomerMutation((request: UpdateProfileRequest) => customersApi.update(customerId, request));

export const useSetMailingAddress = (customerId: string) =>
  useCustomerMutation((address: PostalAddress | null) =>
    customersApi.setMailingAddress(customerId, address),
  );

export const useChangeStatus = (customerId: string) =>
  useCustomerMutation((change: { status: CustomerStatus; reason: string }) =>
    customersApi.changeStatus(customerId, change.status, change.reason),
  );

export const useUploadDocument = (customerId: string) =>
  useCustomerMutation((request: UploadDocumentRequest) =>
    customersApi.uploadDocument(customerId, request),
  );

/** Verifies a document, or rejects it when a reason is given. */
export const useReviewDocument = () =>
  useCustomerMutation((review: { documentId: string; rejectBecause?: string }) =>
    review.rejectBecause
      ? customersApi.rejectDocument(review.documentId, review.rejectBecause)
      : customersApi.verifyDocument(review.documentId),
  );

export const useSubmitApplication = (customerId: string | null) =>
  useCustomerMutation((branchCode: string) =>
    customersApi.submitApplication(customerId, branchCode),
  );

export const useMoveApplication = () =>
  useCustomerMutation((move: { applicationId: string; step: ApplicationStep; text?: string }) =>
    customersApi.moveApplication(move.applicationId, move.step, move.text),
  );

export const useAddJointHolder = (customerId: string) =>
  useCustomerMutation((accountId: string) => customersApi.addJointHolder(customerId, accountId));

export const useEndRelationship = () =>
  useCustomerMutation((end: { relationshipId: string; reason: string }) =>
    customersApi.endRelationship(end.relationshipId, end.reason),
  );
