# Payment Management module (planned, not implemented)

**Status:** placeholder only. There is no code, no database schema and no endpoint for this module.

**Intended responsibility:** Bill payments and payment instructions. Depends on Fund Transfer and Account Management contracts only.

**Planned schema:** `payment`

## How to add it

Follow [docs/03-architecture/modular-monolith-design.md](../../../docs/03-architecture/modular-monolith-design.md#adding-a-module):

1. Create `Banking.Modules.PaymentManagement.{Domain,Application,Contracts,Infrastructure,Presentation}` mirroring Account Management.
2. Implement `IModule` in Infrastructure and add it to `ModuleCatalog` in the host.
3. Own a dedicated `ModuleDbContext` with its own schema and migrations.
4. Expose permissions through `IModulePermissionProvider`; annotate every request with `[RequiresPermission]`.
5. Talk to other modules only through their `*.Contracts` projects or integration events. The architecture tests enforce this.
