# Role workflows: API contract

Contract between the React app and the API for the role-based banking workflows. All paths are under
`/api/v1`. JSON is camelCase; enums are strings; timestamps are ISO-8601 UTC; money is a JSON number.
Errors are RFC 9457 problem details with a stable `code`. Lists use `PagedResult<T>`
(`items, page, pageSize, totalCount, totalPages`).

## Roles and what they do

| Role | Portal | Work |
|---|---|---|
| Customer | Personal banking | Complete profile (KYC details), apply for an account and track it, ask to close one, send money within the bank or to another bank, view balances and statements |
| Teller (bank employee) | My work | Task queue; review account applications (approve/reject); review high-value transfers; cash deposits and withdrawals; look up customers and accounts |
| BranchManager | Team | Team board: who is doing what right now; assign and create tasks; branch performance vs targets; also approves, freezes, unfreezes and closes accounts |
| BankAdmin | Insights | Bank-wide dashboard: customers, employees, accounts, transfers, targets vs actual per branch, task throughput; sets monthly targets |
| Auditor | Audit | Independent checker: reads the audit trail (who did what, what was denied), transactions, accounts, customers, settings and insights bank-wide; changes nothing |

## Permissions (from `GET /me`)

| Permission | Granted to |
|---|---|
| `accounts.read`, `accounts.balance.read` | all roles (data scope applies) |
| `accounts.read.any` | BankAdmin, BranchManager, Teller, Auditor (staff account browsing) |
| `accounts.apply` | Customer |
| `accounts.create` | BankAdmin, BranchManager, Teller |
| `accounts.approve` | BankAdmin, BranchManager, Teller |
| `accounts.freeze` | BankAdmin, BranchManager |
| `accounts.closure.request` | Customer |
| `accounts.close` | BankAdmin, BranchManager (decide on closure requests) |
| `customers.self` | Customer |
| `customers.read` | BankAdmin, BranchManager, Teller, Auditor |
| other `customers.*` | see the [authorization matrix](../06-security/authorization-matrix.md) |
| `transfers.initiate` | Customer |
| `transfers.read` | all roles (data scope applies) |
| `transfers.browse` | Auditor (list transfers without an account; customers always see their own) |
| `transfers.review` | BankAdmin, BranchManager, Teller |
| `cash.post` | BranchManager, Teller |
| `branches.read` | all roles |
| `tasks.work` | BranchManager, Teller |
| `tasks.manage` | BankAdmin, BranchManager |
| `employees.read` | BankAdmin, BranchManager, Auditor |
| `insights.read` | BankAdmin, Auditor |
| `audit.read` | Auditor |
| `insights.branch` | BankAdmin, BranchManager |
| `targets.manage` | BankAdmin |

## Accounts

| Method | Path | Permission | Body → Result |
|---|---|---|---|
| GET | `accounts` | accounts.read | query `status, branchCode, customerId, page, pageSize` → `PagedResult<AccountSummary>` |
| GET | `accounts/{id}` | accounts.read | → `AccountDetails` |
| GET | `accounts/{id}/balance` | accounts.balance.read | → `AccountBalance` (from the ledger) |
| GET | `accounts/types` | accounts.read | → `AccountTypeDto[]` |
| POST | `accounts/applications` | accounts.apply | `{ accountTypeCode, currency, branchCode }` → `CreateAccountResult` (201). 422 `account.customer_not_eligible` until the profile is complete |
| POST | `accounts` | accounts.create | `{ customerId, accountTypeCode, currency, branchCode }` → `CreateAccountResult` (201) |
| POST | `accounts/{id}/approve` | accounts.approve | `{}` → 204. 422 `account.maker_checker_violation` if approver = requester |
| POST | `accounts/{id}/reject` | accounts.approve | `{ reason }` → 204 |
| POST | `accounts/{id}/freeze` | accounts.freeze | `{ reason }` → 204 |
| POST | `accounts/{id}/unfreeze` | accounts.freeze | `{ reason }` → 204 |
| POST | `accounts/{id}/closure` | accounts.closure.request | `{ reason }` → 204. Own account only (else 404) |
| POST | `accounts/{id}/closure/withdraw` | accounts.closure.request | `{}` → 204 |
| GET | `accounts/closures` | accounts.close | → `PendingClosure[]` in the caller's branches, oldest first |
| POST | `accounts/{id}/closure/approve` | accounts.close | `{}` → 204. The account becomes `Closed` for good |
| POST | `accounts/{id}/closure/decline` | accounts.close | `{ reason }` → 204. The customer sees the reason |

```ts
AccountSummary { accountId, maskedAccountNumber, customerId, accountTypeCode, currency, branchCode,
                 status: 'PendingApproval'|'Active'|'Frozen'|'Closed'|'Rejected', requestedAtUtc }
AccountDetails { accountId, accountNumber, customerId, accountTypeCode, currency, branchCode, status,
                 requestedAtUtc, activatedAtUtc, closedAtUtc, requestedBy,
                 statusHistory: { fromStatus, toStatus, reason, changedBy, changedAtUtc }[],
                 closureRequest: { status: 'Pending'|'Approved'|'Declined'|'Withdrawn', reason, requestedAtUtc,
                                   decidedAtUtc, decisionReason } | null /* the latest */ }
PendingClosure { accountId, maskedAccountNumber, customerId, accountTypeCode, currency, branchCode, reason,
                 requestedAtUtc }
AccountBalance { accountId, ledgerBalance, availableBalance, currency, asOfUtc, source }
AccountTypeDto { code, name, category: 'Savings'|'Current'|'Salary' }
CreateAccountResult { accountId, maskedAccountNumber, status }
```

Currencies: `USD, EUR, GBP, INR`.

### Closing an account

The customer asks, a branch manager or administrator decides. The account stays usable in between. Both steps need a
zero balance (422 `account.non_zero_balance`) and no transfer in review or clearing (422 `account.unsettled_transfers`),
because an interbank transfer can still come back. One request at a time (422 `account.closure_already_requested`); only
`Active` accounts (422 `account.closure_not_available`). Closing never deletes the ledger, statements or audit records.

## Customers

| Method | Path | Permission | Body → Result |
|---|---|---|---|
| GET | `customers/me` | customers.self | → `CustomerProfile`; 404 `not_found` when not filled in yet |
| PUT | `customers/me` | customers.self | `UpdateProfile` → `CustomerProfile` |
| GET | `customers` | customers.read | query `search, page, pageSize` → `PagedResult<CustomerSummary>` |
| GET | `customers/{id}` | customers.view | → `CustomerProfile` |

Applications, documents, KYC, joint holders and all filters: [Customer Management API](customer-management-api.md). The
types below show the basic fields only.

```ts
UpdateProfile { firstName, lastName, email, phone, dateOfBirth /* yyyy-MM-dd */, addressLine, city,
                postalCode, country, nationalId /* required the first time, null keeps it */, occupation }
CustomerProfile { customerId, firstName, lastName, fullName, email, phone, dateOfBirth, addressLine, city,
                  postalCode, country, nationalIdMasked, occupation, kycStatus: 'Pending'|'Verified',
                  createdAtUtc, updatedAtUtc }
CustomerSummary { customerId, fullName, email, phone, kycStatus, createdAtUtc }
```

KYC becomes `Verified` when the customer's documents are verified, or when their first account is approved unless
`customers.onboarding.required` is on.

## Transfers, ledger and cash

| Method | Path | Permission | Body → Result |
|---|---|---|---|
| GET | `transfers/banks` | transfers.read | → `PartnerBank[]` |
| POST | `transfers/beneficiaries/lookup` | transfers.initiate | `{ accountNumber }` → `BeneficiaryLookup`; 404 when no such active account |
| POST | `transfers` | transfers.initiate | `CreateTransfer` → `Transfer` (201) |
| GET | `transfers` | transfers.read | query `status, type, accountId, page, pageSize` → `PagedResult<Transfer>`. Employees: `accountId` or `status=PendingReview` required, else 400 |
| GET | `transfers/{id}` | transfers.read | → `Transfer` |
| POST | `transfers/{id}/approve` | transfers.review | `{}` → `Transfer` |
| POST | `transfers/{id}/reject` | transfers.review | `{ reason }` → `Transfer` |
| GET | `ledger/accounts/{accountId}/entries` | transfers.read | query `page, pageSize` → `PagedResult<LedgerEntry>` |
| POST | `cash/deposits` | cash.post | `{ accountId, amount, narrative? }` → `LedgerEntry` |
| POST | `cash/withdrawals` | cash.post | `{ accountId, amount, narrative? }` → `LedgerEntry` |

```ts
PartnerBank { code, name }
BeneficiaryLookup { accountNumberMasked, holderName /* e.g. "Priya S." */, currency }
CreateTransfer { sourceAccountId, type: 'Internal'|'Interbank', amount, remarks?,
                 destinationAccountNumber? /* Internal: 12-digit account number */,
                 beneficiaryName?, beneficiaryAccountNumber?, bankCode? /* Interbank */ }
Transfer { transferId, reference, type: 'Internal'|'Interbank',
           status: 'PendingReview'|'Processing'|'Completed'|'Rejected'|'Failed'|'Returned',
           sourceAccountId, sourceAccountMasked, destinationAccountId, destinationAccountMasked,
           beneficiaryName, bankCode, bankName, amount, currency, remarks, branchCode,
           initiatedBy, initiatedAtUtc, reviewedBy, reviewedAtUtc, completedAtUtc, failureReason }
LedgerEntry { entryId, accountId, kind: 'Deposit'|'Withdrawal'|'TransferIn'|'TransferOut'|'InterbankOut'|'InterbankReturn'|'OpeningBalance'|'Reversal',
              amount /* signed: credit > 0, debit < 0 */, currency, balanceAfter, description,
              transferId, postedAtUtc }
```

Rules:
- Internal transfers need both accounts `Active` and in the same currency; they settle immediately (`Completed`).
- Interbank transfers debit the source at once and go to `Processing`; the (synthetic) clearing network settles them
  after a short delay (`Completed`) or returns them (`Returned`, funds credited back). An account number ending in
  `0000` is returned by the synthetic network, for demonstrating the failure path.
- Transfers above the review threshold (10,000 in the account currency) wait in `PendingReview` until an employee
  of the source account's branch approves (then they execute) or rejects them. No funds move before approval.
- Insufficient funds: 422 `transfer.insufficient_funds`. Daily limit 50,000 per account: 422 `transfer.daily_limit_exceeded`.

## Operations: branches, tasks, team, insights, targets

| Method | Path | Permission | Body → Result |
|---|---|---|---|
| GET | `branches` | branches.read | → `Branch[]` |
| GET | `tasks/my` | tasks.work | → `MyWork` |
| POST | `tasks/{id}/claim` | tasks.work | `{}` → `WorkTask` (Open → Assigned to me) |
| POST | `tasks/{id}/start` | tasks.work | `{}` → `WorkTask` (→ InProgress; my other InProgress task goes back to Assigned) |
| POST | `tasks/{id}/release` | tasks.work | `{}` → `WorkTask` (→ Open, unassigned) |
| POST | `tasks/{id}/complete` | tasks.work | `{ note? }` → `WorkTask` |
| GET | `tasks` | tasks.manage | query `status, assignee, branchCode, type, page, pageSize` → `PagedResult<WorkTask>` |
| POST | `tasks` | tasks.manage | `{ title, description?, branchCode, priority, assigneeSubjectId?, dueAtUtc? }` → `WorkTask` (201) |
| POST | `tasks/{id}/assign` | tasks.manage | `{ assigneeSubjectId }` → `WorkTask` |
| GET | `team` | tasks.manage | → `TeamBoard` |
| GET | `employees` | employees.read | → `Employee[]` |
| GET | `insights/overview` | insights.read | → `InsightsOverview` |
| GET | `insights/branches` | insights.branch | query `month?` → `BranchPerformance[]` (manager: own branches) |
| GET | `targets` | targets.manage | query `month` (yyyy-MM) → `BranchTarget[]` |
| PUT | `targets` | targets.manage | `BranchTarget` → `BranchTarget` |

```ts
Branch { code, name, city }
WorkTask { taskId, type: 'AccountApproval'|'TransferReview'|'General', title, description, branchCode,
           priority: 'Low'|'Normal'|'High', status: 'Open'|'Assigned'|'InProgress'|'Completed'|'Cancelled',
           relatedResourceId, assigneeSubjectId, assigneeName, createdBy, createdAtUtc, assignedAtUtc,
           startedAtUtc, completedAtUtc, completedBy, completionNote, dueAtUtc }
MyWork { current: WorkTask | null, assigned: WorkTask[], available: WorkTask[], completedToday: number }
TeamMember { subjectId, fullName, jobTitle, role, branchCode, currentTask: WorkTask | null,
             assignedCount, completedToday, lastActivityAtUtc }
TeamBoard { members: TeamMember[], unassigned: WorkTask[], inProgressCount, completedToday }
Employee { subjectId, fullName, email, role, jobTitle, branchCode, managerSubjectId, isActive }
InsightsOverview {
  asOfUtc, month,
  customers: { total, newThisMonth, verified },
  employees: { total, byRole: Record<string, number> },
  accounts: { total, byStatus: Record<string, number>, openedThisMonth, pendingApproval },
  transfers: { today, thisMonth, pendingReview, failedOrReturned, byType: Record<string, number>,
               volumeThisMonth: { currency, amount }[] },
  tasks: { open, inProgress, completedToday, averageCompletionMinutes },
  branches: BranchPerformance[] }
BranchPerformance { branchCode, branchName, month, newAccounts, newAccountsTarget, transactions,
                    transactionsTarget, employees, openTasks }
BranchTarget { branchCode, month, newAccountsTarget, transactionsTarget }
```

Tasks are created and closed by the system from integration events:
- an account application (`AccountCreated`) opens an `AccountApproval` task in the account's branch;
  approval or rejection completes it, crediting whoever acted;
- a transfer waiting for review opens a `TransferReview` task; approval or rejection completes it.

The UI refreshes work queues, the team board and insights every 5 seconds, so a manager sees an employee's
current task change without reloading.

## Audit trail (auditor)

| Method | Path | Permission | Query → Result |
|---|---|---|---|
| GET | `audit/entries` | audit.read | `outcome, actor, from, to, page, pageSize` → `PagedResult<AuditEntry>`, newest first |
| GET | `audit/summary` | audit.read | `from, to` → `{ succeeded, failed, denied }` |

```ts
AuditEntry { id, occurredOnUtc, action, module, outcome: 'Succeeded'|'Failed'|'Denied', actor, resourceId,
             correlationId, failureReason }
```

## Development identities

| Subject | Role | Scope |
|---|---|---|
| dev-admin | BankAdmin | bank-wide |
| dev-auditor | Auditor | bank-wide |
| dev-manager | BranchManager | BR001 |
| dev-manager2 | BranchManager | BR002 |
| dev-teller | Teller | BR001 |
| dev-teller2 | Teller | BR001 |
| dev-teller3 | Teller | BR002 |
| dev-customer | Customer | existing customer with accounts |
| dev-customer2 | Customer | second existing customer (transfer recipient) |
| dev-newcustomer | Customer | brand-new customer: no profile, no accounts |

## Sign-in and sign-up (bank-issued tokens)

The API issues its own access tokens (HS256, issuer `banking-platform`, audience `banking-platform-api`). Developer
tokens from `dev-jwt.py` keep working. All `auth/*` endpoints are anonymous.

| Method | Path | Body → Result |
|---|---|---|
| GET | `auth/options` | → `SignInOptions` |
| POST | `auth/signin` | `{ email, password }` → `Session`. 401 `auth.invalid_credentials` (same message for unknown email and wrong password); 423 `auth.locked_out` with `detail` saying when to retry; 403 `auth.disabled` |
| POST | `auth/signup` | `{ firstName, lastName, email, password }` → `Session` (201, already signed in as a Customer). 403 `auth.signup_closed` when the admin turned sign-up off; 409 `auth.email_taken`; 400 validation (`errors.password` etc.) |

```ts
SignInOptions { passwordSignInEnabled: boolean, selfSignupEnabled: boolean, passwordMinLength: number,
                demoAccounts: { email, displayName, role, branchCode: string|null }[] /* Development only, else [] */,
                demoPassword: string|null /* Development only */ }
Session { accessToken, expiresAtUtc, subjectId, displayName, role }
```
Token claims: `sub`, `role`, `name`, `given_name`, `family_name`, `email`. A new customer has no profile yet
(`customers/me` → 404); prefill the profile form from `given_name`, `family_name`, `email`.
Password rule: at least 10 characters with a letter and a digit, and not containing the email's local part.

## Bank settings (administrator)

Every runtime switch and limit is a setting. The list is generic: render it from the definitions, grouped by
`category`, so new settings appear without UI changes. Changes apply immediately (no restart) and are audited.

| Method | Path | Permission | Body → Result |
|---|---|---|---|
| GET | `settings` | settings.read (Admin, Auditor) | → `SettingGroup[]` |
| PUT | `settings/{key}` | settings.manage (Admin) | `{ value: string }` → `Setting`. 422 `settings.invalid_value` (out of range / wrong type), 404 unknown key |
| GET | `fx/rates` | transfers.read (everyone) | → `FxRates` |
| PUT | `fx/rates/{currency}` | settings.manage | `{ unitsPerBase: number }` → `FxRate` |
| GET | `fx/quote` | transfers.read | query `from, to, amount` → `FxQuote`. 422 `fx.disabled` when cross-currency is off |
| GET | `transfers/banks/manage` | settings.manage | → `PartnerBankAdmin[]` (enabled and disabled) |
| PUT | `transfers/banks/{code}` | settings.manage | `{ name, isEnabled }` → `PartnerBankAdmin` (creates when new; code 2-11 letters/digits) |

```ts
SettingGroup { category, settings: Setting[] }
Setting { key, label, description, type: 'Boolean'|'Integer'|'Decimal', value /* string */, defaultValue,
          min: number|null, max: number|null, unit: string|null, updatedBy: string|null, updatedAtUtc: string|null }
FxRates { baseCurrency: 'USD', spreadPercent, enabled, rates: FxRate[] }
FxRate { currency, unitsPerBase /* 1 USD = unitsPerBase units */, updatedBy, updatedAtUtc }
FxQuote { fromCurrency, toCurrency, amount, midRate, rate /* after margin */, convertedAmount, spreadPercent, asOfUtc }
PartnerBankAdmin { code, name, isEnabled }
```

Balances and entries come from Transaction Management. The daily transfer limit is no longer a setting: see
`transactions/limits` in [transaction-management-api.md](transaction-management-api.md).

Settings (key → meaning, default):

| Category | Key | Type | Default |
|---|---|---|---|
| Transfers | `transfers.internal.enabled` | Boolean | true |
| Transfers | `transfers.interbank.enabled` | Boolean | true |
| Transfers | `transfers.reviewThreshold` | Decimal (account currency) | 10000 |
| Transfers | `transactions.ownTransfers.enabled` | Boolean | true |
| Transfers | `transfers.clearingDelaySeconds` | Integer | 10 |
| Foreign exchange | `fx.enabled` | Boolean | true |
| Foreign exchange | `fx.spreadPercent` | Decimal % | 0.5 |
| Accounts | `accounts.applications.enabled` | Boolean | true |
| Accounts | `accounts.maxPendingApplications` | Integer | 3 |
| Sign-in | `signin.selfSignup.enabled` | Boolean | true |
| Sign-in | `signin.maxFailedAttempts` | Integer | 5 |
| Sign-in | `signin.lockoutMinutes` | Integer | 15 |
| Sign-in | `signin.sessionHours` | Integer | 8 |
| Operations | `operations.accountApprovalDueHours` | Integer | 24 |
| Operations | `operations.transferReviewDueHours` | Integer | 2 |

Errors when a switch is off: 422 `transfer.internal_disabled`, `transfer.interbank_disabled`,
`account.applications_closed`, `fx.disabled`.

## Cross-currency transfers

- Internal transfers may go to an account in another currency when `fx.enabled`: the source is debited `amount` in
  its currency, the destination credited `convertedAmount` in its currency.
- Interbank transfers take an optional `destinationCurrency` (default: the source currency); the beneficiary
  receives `convertedAmount` in that currency.
- `rate = (unitsPerBase[to] / unitsPerBase[from]) × (1 − spreadPercent/100)`, `convertedAmount` rounded down to
  2 decimals. Same currency: rate 1, no margin.
- `CreateTransfer` gains `destinationCurrency?`. `Transfer` gains `destinationAmount, destinationCurrency, exchangeRate`
  (equal to `amount, currency, 1` for same-currency transfers).
- Review threshold and daily limit stay in the source account's currency.
- Rates are set by the administrator; they are not live market rates. Seeded: EUR 0.92, GBP 0.79, INR 83.
