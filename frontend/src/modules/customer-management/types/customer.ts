/** Mirrors the Customer Management API contract (docs/05-api/customer-management-api.md). */
export type KycStatus = 'Pending' | 'Verified' | 'Rejected' | 'Expired';
export type CustomerStatus = 'Prospect' | 'Active' | 'Suspended' | 'Closed';

export interface PostalAddress {
  readonly addressLine: string;
  readonly city: string;
  readonly postalCode: string;
  readonly country: string;
}

export interface CustomerProfile extends PostalAddress {
  readonly customerId: string;
  readonly customerNumber: string;
  readonly status: CustomerStatus;
  readonly firstName: string;
  readonly lastName: string;
  readonly fullName: string;
  readonly email: string;
  readonly phone: string;
  readonly dateOfBirth: string;
  readonly nationalIdMasked: string;
  readonly occupation: string;
  readonly kycStatus: KycStatus;
  readonly kycExpiresOn: string | null;
  readonly homeBranchCode: string | null;
  /** Null: mail goes to the residential address. */
  readonly mailingAddress: PostalAddress | null;
  readonly createdAtUtc: string;
  readonly updatedAtUtc: string | null;
}

export interface UpdateProfileRequest extends PostalAddress {
  readonly firstName: string;
  readonly lastName: string;
  readonly email: string;
  readonly phone: string;
  readonly dateOfBirth: string;
  /** Required the first time; null keeps the stored value. */
  readonly nationalId: string | null;
  readonly occupation: string;
}

export interface RegisterCustomerRequest extends UpdateProfileRequest {
  readonly branchCode: string;
}

export interface CustomerSummary {
  readonly customerId: string;
  readonly customerNumber: string;
  readonly fullName: string;
  readonly email: string;
  readonly phone: string;
  readonly status: CustomerStatus;
  readonly kycStatus: KycStatus;
  readonly kycExpiresOn: string | null;
  readonly createdAtUtc: string;
}

export type CustomerSort = 'Name' | 'Registered' | 'Number';

export interface CustomerListFilter {
  readonly search: string;
  readonly status: CustomerStatus | '';
  readonly kycStatus: KycStatus | '';
  readonly registeredFrom: string;
  readonly registeredTo: string;
  readonly sort: CustomerSort;
  readonly descending: boolean;
  readonly page: number;
  readonly pageSize: number;
}

export type ApplicationStatus =
  'Submitted' | 'UnderReview' | 'InformationRequested' | 'Approved' | 'Rejected' | 'Withdrawn';

/** Statuses in which an application can still change. */
export const OPEN_APPLICATION: readonly ApplicationStatus[] = [
  'Submitted',
  'UnderReview',
  'InformationRequested',
];

export interface CustomerApplication {
  readonly applicationId: string;
  readonly customerId: string;
  readonly customerNumber: string;
  readonly customerName: string;
  readonly branchCode: string;
  readonly channel: 'Online' | 'Branch';
  readonly status: ApplicationStatus;
  readonly note: string | null;
  /** Null for customers, like every other employee id. */
  readonly submittedBy: string | null;
  readonly submittedAtUtc: string;
  readonly reviewedBy: string | null;
  readonly decidedAtUtc: string | null;
  /** Oldest first; empty in lists. */
  readonly history: readonly ApplicationEvent[];
}

export interface ApplicationEvent {
  readonly fromStatus: ApplicationStatus | null;
  readonly toStatus: ApplicationStatus;
  readonly note: string | null;
  readonly actor: string | null;
  readonly occurredAtUtc: string;
}

export type ApplicationStep =
  'start-review' | 'request-information' | 'resubmit' | 'approve' | 'reject' | 'withdraw';

export interface ApplicationFilter {
  readonly status: ApplicationStatus | '';
  readonly customerId?: string;
  readonly page: number;
  readonly pageSize: number;
}

export type DocumentCategory = 'Identity' | 'Address';
export type DocumentType =
  | 'Passport'
  | 'NationalIdCard'
  | 'DrivingLicence'
  | 'UtilityBill'
  | 'BankStatement'
  | 'TenancyAgreement';
export type DocumentStatus = 'Pending' | 'Verified' | 'Rejected' | 'Expired';

export const DOCUMENT_TYPES: Readonly<Record<DocumentCategory, readonly DocumentType[]>> = {
  Identity: ['Passport', 'NationalIdCard', 'DrivingLicence'],
  Address: ['UtilityBill', 'BankStatement', 'TenancyAgreement'],
};

export const DOCUMENT_TYPE_NAMES: Readonly<Record<DocumentType, string>> = {
  Passport: 'Passport',
  NationalIdCard: 'National ID card',
  DrivingLicence: 'Driving licence',
  UtilityBill: 'Utility bill',
  BankStatement: 'Bank statement',
  TenancyAgreement: 'Tenancy agreement',
};

export const MAX_DOCUMENT_BYTES = 5 * 1024 * 1024;

export interface CustomerDocument {
  readonly documentId: string;
  readonly customerId: string;
  readonly category: DocumentCategory;
  readonly type: DocumentType;
  readonly numberMasked: string | null;
  readonly expiresOn: string | null;
  readonly fileName: string;
  readonly contentType: string;
  readonly sizeBytes: number;
  readonly status: DocumentStatus;
  readonly rejectionReason: string | null;
  readonly uploadedBy: string | null;
  readonly uploadedAtUtc: string;
  readonly reviewedBy: string | null;
  readonly reviewedAtUtc: string | null;
}

export interface UploadDocumentRequest {
  readonly type: DocumentType;
  readonly documentNumber: string;
  readonly expiresOn: string;
  readonly file: File;
}

export interface CustomerKyc {
  readonly status: KycStatus;
  readonly expiresOn: string | null;
  readonly requirements: readonly {
    readonly category: DocumentCategory;
    readonly status: DocumentStatus | 'Missing';
  }[];
  readonly history: readonly KycRecord[];
}

export interface KycRecord {
  readonly status: KycStatus;
  readonly basis: 'Documents' | 'AccountApproval' | 'DetailsChanged' | 'Imported';
  readonly reason: string | null;
  readonly expiresOn: string | null;
  readonly decidedBy: string | null;
  readonly decidedAtUtc: string;
}

export interface CustomerAccount {
  readonly accountId: string;
  readonly maskedAccountNumber: string;
  readonly accountTypeCode: string;
  readonly currency: string;
  readonly branchCode: string;
  readonly status: 'PendingApproval' | 'Active' | 'Frozen' | 'Closed' | 'Rejected';
  readonly holderRole: 'Primary' | 'Secondary';
}

export interface CustomerTransaction {
  readonly entryId: string;
  readonly accountId: string;
  readonly maskedAccountNumber: string;
  readonly kind: string;
  /** Signed: money in is positive. */
  readonly amount: number;
  readonly currency: string;
  readonly description: string;
  readonly postedAtUtc: string;
}

export interface CustomerRelationship {
  /** Null for the primary holder, who comes from the account itself. */
  readonly relationshipId: string | null;
  readonly accountId: string;
  readonly maskedAccountNumber: string;
  readonly holderCustomerId: string;
  readonly holderName: string;
  readonly holderRole: 'Primary' | 'Secondary';
  readonly startedAtUtc: string | null;
  readonly startedBy: string | null;
  readonly endedAtUtc: string | null;
  readonly endedBy: string | null;
  readonly endReason: string | null;
}

export interface CustomerAuditEntry {
  readonly action: string;
  readonly relatedId: string | null;
  readonly details: string | null;
  readonly actor: string;
  readonly correlationId: string | null;
  readonly occurredAtUtc: string;
}

export const CustomerPermissions = {
  self: 'customers.self',
  read: 'customers.read',
  register: 'customers.register',
  manage: 'customers.manage',
  reviewApplications: 'customers.applications.review',
  reviewKyc: 'customers.kyc.review',
  readAudit: 'customers.audit.read',
} as const;

export type NotificationKind =
  | 'AccountOpened'
  | 'AccountDeclined'
  | 'AccountClosed'
  | 'ClosureDeclined'
  | 'TransferCompleted'
  | 'TransferDeclined'
  | 'TransferFailed'
  | 'TransferReturned'
  | 'ApplicationApproved'
  | 'ApplicationDeclined'
  | 'InformationRequested'
  | 'DocumentRejected';

export interface CustomerNotification {
  readonly id: string;
  readonly kind: NotificationKind;
  readonly relatedId: string;
  /** The last digits of an account, or the amount of a transfer. */
  readonly detail: string | null;
  readonly createdAtUtc: string;
  readonly isRead: boolean;
}

/** GET customers/me/notifications: the latest 30, newest first. */
export interface CustomerNotifications {
  readonly unread: number;
  readonly items: readonly CustomerNotification[];
}
