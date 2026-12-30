# ADR-0012: Customer onboarding, documents and joint holders

- Status: Accepted
- Date: 2026-12-30

## Context

Customer Management had a profile and a KYC flag that was set when the first account was approved. The bank needs
applications, documents, reviews, joint holders and an audit history, without breaking existing customers or rewriting
Account and Transaction Management.

## Decision

1. Extend the existing `Customer` aggregate and `customer` schema. The migration only adds: existing customers get a
   customer number, a status and one imported KYC record.
2. Keep the existing route (first approved account verifies the customer). `customers.onboarding.required` turns it off.
3. Store document files encrypted in SQL Server, in a table of their own.
4. Account Management keeps the primary holder. Customer Management stores joint holders only, and they get no
   transaction rights.
5. Work out KYC expiry when reading instead of changing rows on a schedule.
6. Stay on SQL Server, although the brief for this module names PostgreSQL. The whole platform runs on it.

## Alternatives considered

- **Files on disk or object storage**: a second store to secure, back up and keep consistent. Better at high volume.
- **Copying every account holder into Customer Management**: two sources for the primary holder.
- **Requiring onboarding at once**: would block existing customers and flows.

## Consequences

- Documents are backed up and committed with their metadata, and the database grows with them.
- Losing the encryption key means losing the files.
- Giving joint holders transaction rights later needs changes in Account and Transaction Management.

## Follow-ups and revisit triggers

- Malware scanning and key rotation before real documents are accepted.
- Move files to object storage if they dominate the database size; only `EncryptedDocumentVault` changes.
