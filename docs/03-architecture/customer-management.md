# Customer Management

Owns customer profiles, onboarding, simulated KYC and joint holders. Schema `customer`; API in
[customer-management-api.md](../05-api/customer-management-api.md); decisions in
[ADR-0012](adr/0012-customer-onboarding-and-documents.md). There is no connection to any government or credit registry:
an employee compares the uploaded documents with the profile.

## Who owns what

| Data | Owner |
|---|---|
| Profile, contact details, addresses, documents, KYC, applications, **joint** holders | Customer Management |
| Accounts and their **primary** holder (`BankAccounts.CustomerId`) | Account Management |
| Balances, transactions | Transaction Management |

Customer Management reads the other two through `IAccountModuleApi` and `ITransactionModuleApi`. They read customers
through `ICustomerModuleApi`. The primary holder is never copied into `CustomerRelationships`.

## Lifecycles

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Prospect: sign up online or register at a branch
    Prospect --> Active: application approved, or first account approved
    Active --> Suspended
    Suspended --> Active
    Prospect --> Closed
    Active --> Closed
    Suspended --> Closed
```

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Submitted
    Submitted --> UnderReview: start review
    UnderReview --> InformationRequested
    InformationRequested --> Submitted: resubmit
    UnderReview --> Approved
    UnderReview --> Rejected
    Submitted --> Withdrawn
    UnderReview --> Withdrawn
    InformationRequested --> Withdrawn
```

- One open application per customer. Submitting needs a document of each category that is not rejected.
- Approval needs KYC `Verified` and activates the customer. A rejected or withdrawn applicant can apply again.
- Closing needs all accounts closed, no joint holding and no open application. Suspending does not freeze accounts.

**KYC** is `Verified` when one identity and one address document are verified and not expired. It is valid until the
earlier expiry date; `Expired` is worked out when read, so no job is needed. Each decision is kept in
`CustomerKycRecords`.

**Two ways to become active.** Before this module, approving a customer's first account verified them. That still works.
Set `customers.onboarding.required` to true to accept only the application route. It is **off** by default.

## Rules

| Rule | Detail |
|---|---|
| Maker-checker | Whoever uploaded a document or submitted an application cannot decide on it |
| Verified identity is locked | Customers cannot change their name, date of birth or government ID online once verified. An employee can; KYC then returns to `Pending` |
| Tellers | Edit prospects only. Managers and administrators edit any customer |
| Branch | Profiles are visible bank-wide to staff. Documents, applications and changes need the customer's home branch or a branch where they hold an account |
| Joint holders | Added by a manager of the account's branch. The holder must be active and verified. They see that the account exists, but cannot transact or read statements |

## Documents

PDF, JPEG or PNG up to 5 MB, recognised by content and not by file name; at most 6 waiting for review per customer. Files
are encrypted with AES-256-GCM and stored in `CustomerDocumentContents`, never on disk or in a web folder. The key comes
from `Modules:CustomerManagement:DocumentEncryptionKey`: empty means uploads answer 503, an invalid value stops start-up.
Only the last four characters of a document number are kept. Only the customer, managers and administrators can open a
file, and each opening by an employee is recorded.

## Notifications

Customers are told about decisions on their applications, documents, accounts, closure requests and transfers. Decisions
made in this module add the notification in the same transaction; the others arrive as events, usually within a few
seconds. A transfer that completed at once is not announced, because the customer saw the result. The app asks for
news every five seconds, shows it on the bell and pops up what is new. There is no email or SMS.

## Audit

`CustomerAuditLogs` is append-only and written in the same database transaction as the change: actor, action, time,
correlation id and a short note. It never contains names, ID numbers or document numbers. The platform audit trail
records commands as before.

## Limits

- Customers registered at a branch have no online sign-in; nothing links them to a user account yet.
- Uploaded files are not scanned for malware. Add a scanner before accepting real documents.
- The document key cannot be rotated yet; files would have to be re-encrypted.
- Adding a joint holder needs the account's ID; there is no account picker.
