# ADR-0008: No object mapper; hand-written projections

- Status: Accepted
- Date: 2026-12-15

## Context

The application layer returns DTOs (`AccountSummaryDto`, `AccountDetailsDto`, `AccountBalanceDto` and others) built from domain aggregates and EF queries. AutoMapper 15+ is commercially licensed (ADR-0006). In a banking context, mapping also decides what data leaves the system: the account number must be masked in lists and full only in authorised detail views.

## Decision

- Write mappings by hand:
  - EF `Select` projections in the read side (`AccountQueries`), so that only the needed columns are fetched;
  - explicit factory methods or constructors for DTOs built from aggregates.
- Masking is explicit at the projection site. `AccountSummaryDto` carries only the masked number. `AccountIdentifier.ToString()` returns the masked form, so accidental logging or string interpolation does not leak the full number.
- Integration-event mapping (`AccountIntegrationEventMapper`) is also hand-written and is unit-tested.
- Mapster (MIT) is the approved fallback if hand-written mapping becomes a real burden. Adopting it needs a new ADR.

## Alternatives considered

| Option | Why rejected |
|---|---|
| AutoMapper 15+ | Commercial licence. Convention-based mapping can silently expose new properties. |
| AutoMapper 14 (last free version) | Unmaintained going forward. |
| Mapster / Mapperly | Viable (MIT). Not needed at current size; explicit code is clearer for data-exposure review. |

## Consequences

Positive
- Every exposed field is visible in code review, with no runtime reflection or configuration to validate.
- EF projections fetch only the columns they need.

Negative
- More boilerplate as DTOs multiply, and new properties must be added in each mapping by hand. Tests and review catch the omissions.

## Follow-ups and revisit triggers

Revisit when mapping code becomes a significant share of new features. Prefer a source generator (Mapperly) or Mapster over reflection-based mappers.
