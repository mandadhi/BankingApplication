# Loan Management module (planned, not implemented)

**Status:** placeholder only. There is no code, no database schema and no endpoint for this module.

**Intended responsibility:** Loan origination and servicing. Uses Customer Management for eligibility and Account Management for disbursement accounts, through their Contracts projects.

**Planned schema:** `loan`

## How to add it

Follow [docs/03-architecture/modular-monolith-design.md](../../../docs/03-architecture/modular-monolith-design.md#adding-a-module):

1. Create `Banking.Modules.LoanManagement.{Domain,Application,Contracts,Infrastructure,Presentation}` mirroring Account Management.
2. Implement `IModule` in Infrastructure and add it to `ModuleCatalog` in the host.
3. Own a dedicated `ModuleDbContext` with its own schema and migrations.
4. Expose permissions through `IModulePermissionProvider`; annotate every request with `[RequiresPermission]`.
5. Talk to other modules only through their `*.Contracts` projects or integration events. The architecture tests enforce this.
