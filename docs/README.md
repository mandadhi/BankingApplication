# Documentation

| Area | Documents |
|---|---|
| Overview | [Project overview](01-overview/project-overview.md) · [Scope](01-overview/scope.md) · [Glossary](01-overview/glossary.md) |
| Requirements | [BRD](02-requirements/BRD.md) · [FRD](02-requirements/FRD.md) |
| Architecture | [Overview](03-architecture/architecture-overview.md) · [HLD](03-architecture/HLD.md) · [LLD](03-architecture/LLD.md) · [Modular monolith](03-architecture/modular-monolith-design.md) · [Backend](03-architecture/backend-architecture.md) · [Frontend](03-architecture/frontend-architecture.md) · [Transaction Management](03-architecture/transaction-management.md) · [Customer Management](03-architecture/customer-management.md) · [Module communication](03-architecture/module-communication.md) · [Deployment](03-architecture/deployment-architecture.md) · [ADRs](03-architecture/adr/README.md) |
| Database | [Design](04-database/database-design.md) · [ERD](04-database/ERD.md) · [Data dictionary](04-database/data-dictionary.md) |
| API | [Conventions](05-api/api-conventions.md) · [Customers](05-api/customer-management-api.md) · [Transactions](05-api/transaction-management-api.md) · [OpenAPI (generated)](05-api/openapi.yaml) |
| Security | [Security architecture](06-security/security-architecture.md) · [Threat model](06-security/threat-model.md) · [Authorization matrix](06-security/authorization-matrix.md) |
| Testing | [Strategy](07-testing/testing-strategy.md) · [Test plan](07-testing/test-plan.md) |
| DevOps | [Docker](08-devops/docker-architecture.md) · [CI/CD](08-devops/ci-cd.md) · [Deployment guide](08-devops/deployment-guide.md) |
| Development | [Coding standards](09-development/coding-standards.md) · [Branching](09-development/branching-strategy.md) · [Contributing](09-development/contribution-guide.md) |

Documents state what is **implemented**, what exists only in the **domain model**, and what is **planned**. When code
and documentation disagree, the code is authoritative. Fix the document in the same change.
