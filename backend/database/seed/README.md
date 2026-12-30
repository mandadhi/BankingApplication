# Seed data

There are no SQL seed scripts on purpose.

- **Reference data** (account types `SAVINGS`, `CURRENT`, `SALARY`) is part of the `account` migration (`HasData`) and
  ships to every environment.
- **Synthetic development data** (access profiles for `dev-*` subjects, demo accounts) is created in code by
  `DevelopmentIdentitySeeder` and `DevelopmentAccountSeeder`. They run only when the host environment is
  `Development` **and** `Database:SeedDevelopmentData=true`, and are idempotent.

All seeded customers, accounts and users are synthetic. Never load production or copied customer data into
development databases.
