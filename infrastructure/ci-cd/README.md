# CI/CD

Workflows live in `.github/workflows` (GitHub requires that location):

- `ci.yml`: backend build and test (with SQL Server via Testcontainers), EF model drift check, migration scripts,
  frontend lint/test/build/audit, gitleaks secret scan, container image builds.
- `sonar.yml`: SonarQube analysis, off until `vars.SONAR_ENABLED == 'true'`.
- `.github/dependabot.yml`: NuGet, npm, Actions and Docker base-image updates.

No deployment pipeline exists yet. See [docs/08-devops/ci-cd.md](../../docs/08-devops/ci-cd.md).
