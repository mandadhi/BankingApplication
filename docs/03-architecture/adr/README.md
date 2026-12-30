# Architecture Decision Records

Each ADR records one significant decision, the alternatives considered and the consequences.
New ADRs take the next number. An ADR is never rewritten after acceptance: to reverse it, add a new ADR that supersedes it and mark the old one *Superseded by ADR-NNNN*.

| # | Title | Status | Date |
|---|---|---|---|
| [0001](0001-modular-monolith.md) | Modular monolith with Clean Architecture modules | Accepted | 2026-12-15 |
| [0002](0002-schema-per-module-dbcontexts.md) | One SQL Server schema and one DbContext per module | Accepted | 2026-12-15 |
| [0003](0003-mediatr-12-licensing.md) | Pin MediatR to 12.5.0 (last Apache-2.0 release) | Accepted | 2026-12-15 |
| [0004](0004-transactional-outbox-in-memory-bus.md) | Transactional outbox per module with an in-process event bus | Accepted | 2026-12-15 |
| [0005](0005-identity-and-access-scope.md) | External IdP for identity, bank-owned access profiles for data scope | Accepted | 2026-12-15 |
| [0006](0006-third-party-dependencies-and-licensing.md) | Third-party dependencies and licensing policy | Accepted | 2026-12-15 |
| [0007](0007-testing-stack.md) | Testing stack: xUnit v3 on Microsoft.Testing.Platform, Shouldly, NSubstitute, Testcontainers | Accepted | 2026-12-15 |
| [0008](0008-no-automapper-hand-written-projections.md) | No object mapper: hand-written projections | Accepted | 2026-12-15 |
| [0009](0009-synthetic-adapters-fail-closed.md) | Synthetic integration adapters are development-only; defaults fail closed | Accepted | 2026-12-15 |
| [0010](0010-react-modular-frontend.md) | React with a modular (feature-module) architecture; separate backend/ and frontend/ folders | Accepted | 2026-12-18 |
| [0011](0011-transaction-management-owns-the-ledger.md) | Transaction Management owns the ledger and posts inside the caller's transaction | Accepted | 2026-12-30 |
| [0012](0012-customer-onboarding-and-documents.md) | Customer onboarding, encrypted documents and joint holders extend the existing customer module | Accepted | 2026-12-30 |

## Template

```markdown
# ADR-NNNN: Title
- Status: Proposed | Accepted | Superseded by ADR-NNNN
- Date: YYYY-MM-DD
## Context
## Decision
## Alternatives considered
## Consequences
## Follow-ups and revisit triggers
```
