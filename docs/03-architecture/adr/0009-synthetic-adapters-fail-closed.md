# ADR-0009: Synthetic integration adapters are development-only; defaults fail closed

- Status: Accepted
- Date: 2026-12-15

## Context

Account Management depends on capabilities that other modules or systems will own:
- **customer eligibility**, owned by Customer Management (KYC status);
- **account balances**, owned by a future ledger.

Neither exists yet. The brief forbids real banking integrations and fake functionality presented as real. Developers still need a working local flow.

## Decision

- The Application layer defines ports: `ICustomerEligibilityService` and `IAccountBalanceProvider`.
- Infrastructure provides two adapters for each port, selected by `Modules:AccountManagement:Integrations` (`CustomerVerification`, `BalanceProvider`):
  - **Unavailable** (the default in `appsettings.json`): throws `DependencyUnavailableException`, which `GlobalExceptionHandler` maps to **HTTP 503** ProblemDetails with code `dependency_unavailable`. Nothing is approved or invented.
  - **Synthetic**: eligibility is an allow-list of synthetic customer ids from configuration. Balances are derived deterministically (SHA-256) and labelled with source `synthetic` in the response.
- `AccountManagementModule.Register` **throws at startup** if any adapter is `Synthetic` and the environment is not Development or Testing. Only `appsettings.Development.json` selects Synthetic.

## Alternatives considered

| Option | Why rejected |
|---|---|
| Always-eligible stub / fixed balances | Silently grants or fabricates banking facts; could ship to production by configuration mistake. |
| Hard-code synthetic adapters only in tests | Developers would have no working local flow. |
| Call a mock HTTP service | Adds infrastructure without adding realism at this stage. |

## Consequences

Positive
- A misconfigured non-development deployment fails at startup, or with 503 at the dependency, instead of producing invented data.
- Responses mark synthetic balances explicitly.

Negative
- In any shared environment, account creation (customer eligibility) and balance reads return 503 until the real modules exist. This is intended.

## Follow-ups and revisit triggers

- Replace the eligibility adapter with a call through `Banking.Modules.CustomerManagement.Contracts` when that module exists.
- Replace the balance adapter when a ledger exists.
- Remove the Synthetic options for each port once its real implementation exists.
