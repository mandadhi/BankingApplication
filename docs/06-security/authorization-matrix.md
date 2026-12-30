# Authorization matrix

**Source of truth:** `AccountManagementPermissionProvider` and `AccountPermissions`
(`backend/src/Modules/AccountManagement/Banking.Modules.AccountManagement.Application/Authorization`). Update this page in
the same change as the provider. Roles are defined in `PlatformRoles` and issued by the identity provider.

## Roles

| Role | Data scope | Source of scope |
|---|---|---|
| `BankAdmin` | Global (all branches, all customers) | Role (requires an active access profile) |
| `Auditor` | Global, **read-only** | Role (requires an active access profile) |
| `BranchManager` | Assigned branches | `identity.UserBranchAssignments` |
| `Teller` | Assigned branches | `identity.UserBranchAssignments` |
| `Customer` | Own customer's accounts | `identity.UserAccessProfiles.CustomerId` |

A user with several roles gets the union of their permissions and scopes. A token role that is not one of the five
platform roles is ignored. No active access profile ⇒ no data, whatever the roles.

## Permission × role (Account Management)

| Permission | BankAdmin | BranchManager | Teller | Auditor | Customer | Used by |
|---|:-:|:-:|:-:|:-:|:-:|---|
| `accounts.read` | ✅ | ✅ | ✅ | ✅ | ✅ | `GetAccountsQuery`, `GetAccountByIdQuery` |
| `accounts.balance.read` | ✅ | ✅ | ✅ | ✅ | ✅ | `GetAccountBalanceQuery` |
| `accounts.create` | ✅ | ✅ | ✅ | ❌ | ❌ | `CreateAccountCommand` |
| `accounts.approve` | ✅ | ✅ | ❌ | ❌ | ❌ | *(planned: activate/reject use cases)* |
| `accounts.freeze` | ✅ | ✅ | ❌ | ❌ | ❌ | *(planned: freeze/unfreeze use cases)* |
| `accounts.closure.request` | ❌ | ❌ | ❌ | ❌ | ✅ | `RequestAccountClosureCommand`, `WithdrawAccountClosureCommand` |
| `accounts.close` | ✅ | ✅ | ❌ | ❌ | ❌ | `ApproveAccountClosureCommand`, `DeclineAccountClosureCommand`, `GetPendingClosuresQuery` |

Additional rule (domain): the approver must not be the requester (maker-checker), so even a BankAdmin cannot
approve an account they opened. The same holds for closing: whoever asked for it cannot decide on it.

## Permission × role (Transaction Management)

Source: `TransactionPermissionProvider`. "Employee" in the requirements is `Teller`; "Administrator" is `BankAdmin`.

| Permission | BankAdmin | BranchManager | Teller | Auditor | Customer |
|---|:-:|:-:|:-:|:-:|:-:|
| `transactions.read`, `transactions.limits.read` | ✅ | ✅ | ✅ | ✅ | ✅ |
| `transactions.browse` | ❌ | ❌ | ❌ | ✅ | ✅ |
| `transactions.cash.post` | ❌ | ✅ | ✅ | ❌ | ❌ |
| `transactions.transfer` | ❌ | ❌ | ❌ | ❌ | ✅ |
| `transactions.reverse` | ❌ | ✅ | ❌ | ❌ | ❌ |
| `transactions.ledger.read` | ✅ | ✅ | ✅ | ✅ | ❌ |
| `transactions.audit.read` | ✅ | ✅ | ❌ | ✅ | ❌ |
| `transactions.limits.manage` | ✅ | ❌ | ❌ | ❌ | ❌ |

On top of the permission: cash needs the account's branch in scope; a transfer needs **both** accounts to belong to the
customer; reading needs one side of the transaction in scope; a reversal needs a branch in scope and someone other than
the maker. Out of scope is always **404**.

**Lists and totals are on demand for employees.** Without `transactions.browse`, `GET transactions`, `summary` and `flow`
need a `customerId` or `accountId` (400 otherwise), so nothing is loaded before the employee opens a customer. Transfers
work the same way: only auditors (`transfers.browse`) and customers list them without an `accountId`; reviewers may
always list `status=PendingReview`, which is their queue.

## Permission × role (Customer Management)

Source: `CustomerManagementPermissionProvider`; resource rules in `CustomerAccess`.

| Permission | BankAdmin | BranchManager | Teller | Auditor | Customer |
|---|:-:|:-:|:-:|:-:|:-:|
| `customers.self` | ❌ | ❌ | ❌ | ❌ | ✅ |
| `customers.read` (search) | ✅ | ✅ | ✅ | ✅ | ❌ |
| `customers.view` | ✅ | ✅ | ✅ | ✅ | ✅ own |
| `customers.contribute` (documents, applications) | ✅ | ✅ | ✅ | ❌ | ✅ own |
| `customers.register` | ✅ | ✅ | ✅ | ❌ | ❌ |
| `customers.manage` (any customer, status, joint holders) | ✅ | ✅ | ❌ | ❌ | ❌ |
| `customers.applications.review`, `customers.kyc.review` | ✅ | ✅ | ❌ | ❌ | ❌ |
| `customers.audit.read` | ✅ | ✅ | ❌ | ✅ | ❌ |

Profiles are visible to staff bank-wide. Documents, applications and changes need the customer's branch; out of scope is
**404**. Nobody decides on their own record or on what they submitted or uploaded, administrators included.

## Platform audit trail

`audit.read` is granted to `Auditor` only. The people whose actions it records, administrators included, do not review it.
The trail has no write endpoint, and the application's database user can only insert and select.

## Endpoint → permission → data scope

| Endpoint | Permission | Scope rule | Out of scope ⇒ |
|---|---|---|---|
| `GET /api/v1/me` | authenticated | Caller's own data only | n/a |
| `GET /api/v1/accounts` | `accounts.read` | SQL filter: global, or `BranchCode ∈ assigned branches`, or `CustomerId = own customer`. Query filters narrow only | Excluded from results (no scope ⇒ empty page) |
| `GET /api/v1/accounts/{id}` | `accounts.read` | `AccountAccessPolicy.IsInScope(customerId, branchCode)` | **404** |
| `GET /api/v1/accounts/{id}/balance` | `accounts.balance.read` | Same as above | **404** |
| `POST /api/v1/accounts` | `accounts.create` | Target `branchCode` must be in the caller's branches (global roles: any) | **403** |
| `GET /health/*` | anonymous | n/a | n/a |
| `GET /openapi/v1.json`, `/scalar` | anonymous, **only when `OpenApi:Enabled`** (Development) | n/a | 404 when disabled |

## Verified behaviour

From the end-to-end tests (`AccountsEndToEndTests`, `ApiSecurityTests`) and the manual smoke run against
synthetic seed data. Cells marked "by rule" follow from the scope rule but were not exercised separately.

| Caller | List | Read other branch / other customer | Create at own branch | Create at other branch |
|---|---|---|---|---|
| dev-admin (BankAdmin) | all 9 seeded accounts | allowed by rule (global scope) | 201 by rule | 201 by rule |
| dev-teller (Teller, BR001) | 5 (BR001 only) | not separately verified (rule: 404) | 201 | 403 |
| dev-customer (Customer) | 3 (own) | 404 | 403 (no permission) | 403 |
| no token / forged token | 401 | 401 | 401 | 401 |

## UI behaviour (not a security control)

The React app reads `/me` and hides navigation and routes (`RequirePermission`) the user lacks. This is usability
only: every call is re-authorized by the API.
