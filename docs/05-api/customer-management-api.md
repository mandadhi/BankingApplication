# Customer Management API

Base path `/api/v1`. Errors, versioning and paging follow the [conventions](api-conventions.md). Rules and lifecycles:
[Customer Management](../03-architecture/customer-management.md). Response types are mirrored in
`frontend/src/modules/customer-management/types/customer.ts`.

| Method | Path | Permission | Request → result |
|---|---|---|---|
| GET, PUT | `customers/me` | `customers.self` | Own profile; 404 until it is filled in |
| GET | `customers/me/notifications` | `customers.self` | → `{ unread, items: [{ id, kind, relatedId, detail, createdAtUtc, isRead }] }`, the latest 30 |
| POST | `customers/me/notifications/read` | `customers.self` | `{ ids }` (1 to 30) → 204; ids of others are ignored |
| POST | `customers` | `customers.register` | Profile fields and `branchCode` → `CustomerProfile` (201) |
| GET | `customers` | `customers.read` | `search` (name, email, phone, number or ID), `status, kycStatus, registeredFrom, registeredTo, sort=Name\|Registered\|Number, descending, page, pageSize` → `PagedResult<CustomerSummary>` |
| GET | `customers/{id}` | `customers.view` | → `CustomerProfile` |
| PUT | `customers/{id}` | `customers.register` | Profile fields → `CustomerProfile` |
| PUT, DELETE | `customers/{id}/mailing-address` | `customers.contribute` | Set or end the mailing address |
| POST | `customers/{id}/status` | `customers.manage` | `{ status, reason }` |
| GET | `customers/{id}/accounts` | `customers.view` | Own and joint accounts, masked |
| GET | `customers/{id}/transactions` | `customers.view` | `take` → latest transactions of their own accounts |
| GET | `customers/{id}/relationships` | `customers.view` | Holders, past ones included |
| POST | `customers/{id}/relationships` | `customers.manage` | `{ accountId }`: make them a joint holder |
| POST | `customer-relationships/{id}/end` | `customers.manage` | `{ reason }` |
| GET | `customers/{id}/kyc` | `customers.view` | Status, what is missing, past decisions |
| GET | `customers/{id}/documents` | `customers.view` | Metadata only |
| POST | `customers/{id}/documents` | `customers.contribute` | `multipart/form-data`: `type, documentNumber, expiresOn, file` |
| GET | `customer-documents/{id}/content` | `customers.view` | The file. Employees also need `customers.kyc.review` |
| POST | `customer-documents/{id}/verify`, `/reject` | `customers.kyc.review` | `/reject`: `{ reason }` |
| GET | `customers/{id}/audit-history` | `customers.audit.read` | `page, pageSize` |
| POST | `customer-applications` | `customers.contribute` | `{ customerId?, branchCode }`; customers leave `customerId` out |
| GET | `customer-applications`, `/{id}` | `customers.view` | `status, customerId, page, pageSize` |
| POST | `customer-applications/{id}/start-review`, `/approve` | `customers.applications.review` | |
| POST | `customer-applications/{id}/request-information` | `customers.applications.review` | `{ note }` |
| POST | `customer-applications/{id}/reject` | `customers.applications.review` | `{ reason }` |
| POST | `customer-applications/{id}/resubmit`, `/withdraw` | `customers.contribute` | `/resubmit`: `{ note? }` |

Customers never see which employee acted on their documents or application.

## Errors

| Status | When |
|---|---|
| 400 | Validation |
| 403 | Permission missing, deciding on your own record, or a branch you do not serve |
| 404 | Unknown, or outside the caller's scope |
| 409 | Someone else changed it at the same time |
| 422 | A rule: `customer.documents_missing`, `.kyc_not_verified`, `.maker_checker_violation`, `.invalid_application_transition`, `.invalid_status_transition`, `.has_open_accounts`, `.has_open_application`, `.verified_identity_locked`, `.national_id_in_use`, `.invalid_document`, `.too_many_pending_documents`, `.invalid_joint_holder`, … |
| 503 | No document encryption key is configured |
