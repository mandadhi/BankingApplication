/** Mirrors the Account Management API contract (docs/05-api/role-workflows-api.md). */
export type AccountStatus = 'PendingApproval' | 'Active' | 'Frozen' | 'Closed' | 'Rejected';

export const ACCOUNT_STATUSES: readonly AccountStatus[] = [
  'PendingApproval',
  'Active',
  'Frozen',
  'Closed',
  'Rejected',
];

export interface AccountSummary {
  readonly accountId: string;
  /** Always masked by the API (last four digits only). */
  readonly maskedAccountNumber: string;
  readonly customerId: string;
  readonly accountTypeCode: string;
  readonly currency: string;
  readonly branchCode: string;
  readonly status: AccountStatus;
  readonly requestedAtUtc: string;
}

export interface AccountStatusChange {
  readonly fromStatus: AccountStatus | null;
  readonly toStatus: AccountStatus;
  readonly reason: string | null;
  readonly changedBy: string;
  readonly changedAtUtc: string;
}

export interface AccountDetails {
  readonly accountId: string;
  readonly accountNumber: string;
  readonly customerId: string;
  readonly accountTypeCode: string;
  readonly currency: string;
  readonly branchCode: string;
  readonly status: AccountStatus;
  readonly requestedAtUtc: string;
  readonly activatedAtUtc: string | null;
  readonly closedAtUtc: string | null;
  readonly requestedBy?: string;
  readonly statusHistory: readonly AccountStatusChange[];
  /** The latest request to close the account. */
  readonly closureRequest?: ClosureRequest | null;
}

export interface ClosureRequest {
  readonly status: 'Pending' | 'Approved' | 'Declined' | 'Withdrawn';
  readonly reason: string;
  readonly requestedAtUtc: string;
  readonly decidedAtUtc: string | null;
  /** Why the bank declined. */
  readonly decisionReason: string | null;
}

/** GET accounts/closures: one request waiting for a manager. */
export interface PendingClosure {
  readonly accountId: string;
  readonly maskedAccountNumber: string;
  readonly customerId: string;
  readonly accountTypeCode: string;
  readonly currency: string;
  readonly branchCode: string;
  readonly reason: string;
  readonly requestedAtUtc: string;
}

export interface AccountBalance {
  readonly accountId: string;
  readonly ledgerBalance: number;
  readonly availableBalance: number;
  readonly currency: string;
  readonly asOfUtc: string;
  readonly source: string;
}

export interface AccountType {
  readonly code: string;
  readonly name: string;
  readonly category: 'Savings' | 'Current' | 'Salary';
}

export interface AccountApplication {
  readonly accountTypeCode: string;
  readonly currency: string;
  readonly branchCode: string;
}

export interface CreateAccountResult {
  readonly accountId: string;
  readonly maskedAccountNumber: string;
  readonly status: AccountStatus;
}

export interface AccountListFilter {
  readonly status: AccountStatus | null;
  readonly branchCode: string | null;
  readonly customerId?: string;
  readonly page: number;
  readonly pageSize: number;
}

export const SUPPORTED_CURRENCIES = ['USD', 'EUR', 'GBP', 'INR'] as const;

/** Permissions owned by the module (see docs/06-security/authorization-matrix.md). */
export const AccountPermissions = {
  read: 'accounts.read',
  readAny: 'accounts.read.any',
  apply: 'accounts.apply',
  create: 'accounts.create',
  approve: 'accounts.approve',
  freeze: 'accounts.freeze',
  /** Decide on closure requests. */
  close: 'accounts.close',
  requestClosure: 'accounts.closure.request',
} as const;

/** Friendly product names when the account types list has not loaded. */
export const ACCOUNT_TYPE_NAMES: Readonly<Record<string, string>> = {
  SAVINGS: 'Savings Account',
  CURRENT: 'Current Account',
  SALARY: 'Salary Account',
};
