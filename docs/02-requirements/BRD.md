# Business Requirements Document: Account Management (first slice)

| | |
|---|---|
| Module | Account Management |
| Release | Platform initialization |
| Status of this document | Draft. Business context in section 1 is **inferred by engineering** and must be confirmed by the product owner. |

## 1. Business context (assumptions)

> The statements in this section are assumptions made during initialization. They are not sourced from a signed-off
> business case.

- The bank needs a single internal platform to manage retail products, replacing ad-hoc tooling. Accounts are the
  foundation: transfers, payments, loans and cards all reference an account.
- Branch staff open accounts for existing customers. Opening must be controlled: a second person approves
  (maker-checker), and every action is attributable and auditable.
- Customers can see their own accounts. Staff can see the accounts of the branches they are assigned to. Bank
  administrators and auditors can see all accounts.
- Account balances are owned by a ledger (future), not by Account Management.
- Regulatory expectations (assumed): segregation of duties, complete audit trail, least-privilege access,
  protection of account numbers and personal data in logs and screens.

## 2. Business objectives

| ID | Objective | Measure (proposed) |
|---|---|---|
| BO-1 | Controlled account opening | 100 % of activated accounts approved by someone other than the requester |
| BO-2 | Traceability | Every state-changing request has an audit entry with actor, outcome and correlation ID |
| BO-3 | Least-privilege visibility | Users can only retrieve accounts within their scope; out-of-scope reads are indistinguishable from non-existent accounts |
| BO-4 | Foundation for future products | Other modules consume account information only through published contracts and events |

## 3. Stakeholders

| Stakeholder | Interest |
|---|---|
| Branch staff (Teller, Branch Manager) | Open and manage accounts at their branches |
| Bank administration (Bank Admin) | Bank-wide account oversight |
| Internal audit (Auditor) | Read-only, bank-wide visibility; audit evidence |
| Customers | View their own accounts |
| Information security | Access control, data protection, audit |
| Engineering | Maintainable boundaries for future modules |

## 4. Business requirements

Status values: **Implemented**, **Domain-only** (rule exists in the domain model, no use case or endpoint),
**Planned**. Details in the [FRD](FRD.md).

| ID | Requirement | Status |
|---|---|---|
| BR-1 | Staff can request a new account for an existing, eligible customer, for an available account type and supported currency, at a branch they are assigned to. | Implemented |
| BR-2 | A new account is not usable until approved; it starts as *Pending approval*. | Implemented |
| BR-3 | Approval requires a different person from the requester (four-eyes). | Domain-only |
| BR-4 | A pending request can be rejected with a reason. | Domain-only |
| BR-5 | An active account can be frozen and unfrozen, with a reason. | Domain-only |
| BR-6 | An account can only be closed when its ledger balance is zero; closing requires a reason. | Domain-only |
| BR-7 | Every status change is recorded with who, when, previous and new status, and reason. | Implemented in the domain and persisted; reachable at runtime only for the opening transition |
| BR-8 | Users see only the accounts within their scope (global / branch / own). | Implemented |
| BR-9 | Users can view an account's balance as provided by the system of record. | Implemented through an adapter; only a synthetic development source exists |
| BR-10 | Account numbers are unique, validated by a check digit, and masked in lists and logs. | Implemented |
| BR-11 | All state-changing actions and all denied actions are audited. | Implemented |
| BR-12 | Other business modules are notified of account lifecycle changes. | Contracts implemented; only "created" is raised today; no consumers yet |
| BR-13 | Customer eligibility is confirmed by Customer Management before opening. | Implemented |
| BR-14 | Duplicate submissions do not create duplicate accounts. | Planned (no idempotency keys) |
| BR-15 | People apply to become customers with documents; a different employee verifies and decides. | Implemented, see [Customer Management](../03-architecture/customer-management.md) |
| BR-16 | An account can have joint holders. | Implemented as a record; joint holders cannot transact |

## 5. Business rules

| ID | Rule | Enforced by |
|---|---|---|
| RULE-1 | Lifecycle: Pending approval → Active or Rejected; Active ⇄ Frozen; Active or Frozen → Closed. Closed and Rejected are final. | `AccountStatusRules` |
| RULE-2 | Approver ≠ requester. | `BankAccount.Activate` |
| RULE-3 | Reject, freeze, unfreeze and close require a reason of at most 500 characters. | `BankAccount` |
| RULE-4 | Close requires a zero ledger balance in the account currency. | `BankAccount.Close` |
| RULE-5 | Only active account types can be used for new accounts. | `BankAccount.Open` |
| RULE-6 | Supported currencies for opening: USD, EUR, GBP, INR (assumption; pending product decision). | `SupportedCurrencies` |

## 6. Roles (business view)

| Role | Can view | Can open | Can approve / freeze / close (when available) |
|---|---|---|---|
| Bank Admin | All accounts | Any branch | Yes |
| Branch Manager | Assigned branches | Assigned branches | Yes |
| Teller | Assigned branches | Assigned branches | No |
| Auditor | All accounts | No | No |
| Customer | Own accounts | No | No |

The authoritative technical matrix is [authorization-matrix.md](../06-security/authorization-matrix.md).

## 7. Out of scope

Funds movement, ledger, interest, fees, statements, cards, loans, payments, notifications, customer onboarding/KYC,
real core-banking integration. See [scope](../01-overview/scope.md).

## 8. Open questions for the product owner

1. Final list of currencies and account types, and who maintains them.
2. Are customers allowed to request accounts themselves (self-service), and does that still need staff approval?
3. Which roles may freeze for regulatory reasons (for example a compliance role not yet modelled)?
4. Retention period for audit entries and status history.
5. Whether successful reads of account details should be audited (today only denied reads are).
