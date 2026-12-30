/** Mirrors the Fund Transfer API contract (docs/05-api/role-workflows-api.md). */
export type TransferType = 'Internal' | 'Interbank';
export type TransferStatus =
  'PendingReview' | 'Processing' | 'Completed' | 'Rejected' | 'Failed' | 'Returned';

export interface PartnerBank {
  readonly code: string;
  readonly name: string;
}

export interface BeneficiaryLookup {
  readonly accountNumberMasked: string;
  readonly holderName: string;
  readonly currency: string;
}

export interface CreateTransferRequest {
  readonly sourceAccountId: string;
  readonly type: TransferType;
  readonly amount: number;
  readonly remarks: string | null;
  readonly destinationAccountNumber?: string;
  readonly beneficiaryName?: string;
  readonly beneficiaryAccountNumber?: string;
  readonly bankCode?: string;
  /** Interbank only: the currency the beneficiary receives (default: the source currency). */
  readonly destinationCurrency?: string;
}

export interface Transfer {
  readonly transferId: string;
  readonly reference: string;
  readonly type: TransferType;
  readonly status: TransferStatus;
  readonly sourceAccountId: string;
  readonly sourceAccountMasked: string;
  readonly destinationAccountId: string | null;
  readonly destinationAccountMasked: string | null;
  readonly beneficiaryName: string | null;
  readonly bankCode: string | null;
  readonly bankName: string | null;
  readonly amount: number;
  readonly currency: string;
  /** Equal to amount/currency/1 for same-currency transfers. Optional for responses from older API versions. */
  readonly destinationAmount?: number;
  readonly destinationCurrency?: string;
  readonly exchangeRate?: number;
  readonly remarks: string | null;
  readonly branchCode: string;
  readonly initiatedBy: string;
  readonly initiatedAtUtc: string;
  readonly reviewedBy: string | null;
  readonly reviewedAtUtc: string | null;
  readonly completedAtUtc: string | null;
  readonly failureReason: string | null;
}

export type LedgerEntryKind =
  | 'Deposit'
  | 'Withdrawal'
  | 'TransferIn'
  | 'TransferOut'
  | 'InterbankOut'
  | 'InterbankReturn'
  | 'OpeningBalance'
  | 'Reversal';

export interface LedgerEntry {
  readonly entryId: string;
  readonly accountId: string;
  readonly kind: LedgerEntryKind;
  /** Signed: credits are positive, debits negative. */
  readonly amount: number;
  readonly currency: string;
  readonly balanceAfter: number;
  readonly description: string | null;
  readonly transferId: string | null;
  readonly postedAtUtc: string;
}

export interface CashRequest {
  readonly accountId: string;
  readonly amount: number;
  readonly narrative: string | null;
}

export interface TransferListFilter {
  readonly status: TransferStatus | null;
  readonly type: TransferType | null;
  readonly accountId: string | null;
  readonly page: number;
  readonly pageSize: number;
}

export const TransferPermissions = {
  /** Auditors: list everyone's transfers without opening an account first. */
  browse: 'transfers.browse',
  initiate: 'transfers.initiate',
  read: 'transfers.read',
  review: 'transfers.review',
  cashPost: 'cash.post',
  /** Administrator: exchange rates, partner banks and bank settings. */
  settingsManage: 'settings.manage',
} as const;

/** GET fx/rates. `unitsPerBase`: how many units of the currency 1 USD buys. */
export interface FxRates {
  readonly baseCurrency: string;
  readonly spreadPercent: number;
  readonly enabled: boolean;
  readonly rates: readonly FxRate[];
}

export interface FxRate {
  readonly currency: string;
  readonly unitsPerBase: number;
  readonly updatedBy: string | null;
  readonly updatedAtUtc: string | null;
}

/** GET fx/quote. `rate` includes the margin; `convertedAmount` is rounded down to cents. */
export interface FxQuote {
  readonly fromCurrency: string;
  readonly toCurrency: string;
  readonly amount: number;
  readonly midRate: number;
  readonly rate: number;
  readonly convertedAmount: number;
  readonly spreadPercent: number;
  readonly asOfUtc: string;
}

export interface PartnerBankAdmin {
  readonly code: string;
  readonly name: string;
  readonly isEnabled: boolean;
}

/** Error codes the send-money screen handles explicitly. */
export const TransferErrorCodes = {
  internalDisabled: 'transfer.internal_disabled',
  interbankDisabled: 'transfer.interbank_disabled',
  fxDisabled: 'fx.disabled',
} as const;
