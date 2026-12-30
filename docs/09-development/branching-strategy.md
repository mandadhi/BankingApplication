# Branching strategy

> **Current state:** the repository is **not yet a git repository**. The strategy below is the proposal to adopt
> when it is placed under version control.

## Model: trunk-based development with short-lived branches

```mermaid
gitGraph
    commit id: "main"
    branch feat/accounts-approve
    commit id: "approve command"
    commit id: "endpoint + tests"
    checkout main
    merge feat/accounts-approve
    branch fix/scope-filter
    commit id: "fix"
    checkout main
    merge fix/scope-filter
    commit id: "release tag v0.2.0" tag: "v0.2.0"
```

- `main` is always releasable: it builds, all tests pass, and CI is green.
- Work happens on short-lived branches cut from `main` and merged back by pull request, ideally within 1–3 days.
- No long-lived `develop` or release branches. Unfinished features are kept off by configuration (for example
  `Modules:<Name>:Enabled`) or by not registering their endpoints, not by long-lived branches.
- Releases are tags on `main` (`vMAJOR.MINOR.PATCH`). A hotfix branch from a tag is created only when `main` has
  moved on and cannot be released.

## Branch names

`<type>/<short-description>`, lower case, hyphenated. Types match Conventional Commits:

| Type | Use for |
|---|---|
| `feat/` | New capability |
| `fix/` | Bug fix |
| `refactor/` | Behaviour-preserving change |
| `docs/` | Documentation only |
| `test/` | Tests only |
| `build/`, `ci/` | Build system, packages, pipelines |
| `chore/` | Anything else that does not change behaviour |
| `security/` | Security fixes (may be handled privately first) |

## Commit messages: Conventional Commits

```
<type>(<scope>): <summary in imperative mood>

<body: why the change is needed>

<footer: BREAKING CHANGE: …, Refs: <ticket>>
```

Scopes are module or area names: `accounts`, `identity`, `audit`, `messaging`, `host`, `ui`, `db`, `ci`, `docs`.

Examples:

- `feat(accounts): add approve account command with maker-checker`
- `fix(identity): ignore inactive access profiles`
- `build(deps): bump Microsoft.EntityFrameworkCore to 10.0.17`

A `BREAKING CHANGE:` footer is required when an API contract, integration event contract or database contract
changes incompatibly.

## Branch protection (to configure on `main`)

- Pull request required; at least one approval; two for changes to `backend/src/Platform/Banking.Platform.Identity`,
  authorization code, `Directory.Packages.props`, migrations or `.github/` (use CODEOWNERS).
- Required checks: `Backend build and test`, `Frontend build and test`, `Secret scan (gitleaks)`,
  `Container images build`.
- Linear history (squash or rebase merge); no force pushes; signed commits recommended.
- Dependabot pull requests follow the same rules.
