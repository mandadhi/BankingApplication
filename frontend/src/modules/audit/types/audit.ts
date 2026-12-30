/** Mirrors the audit API (docs/05-api/role-workflows-api.md). */
export const AUDIT_OUTCOMES = ['Succeeded', 'Failed', 'Denied'] as const;
export type AuditOutcome = (typeof AUDIT_OUTCOMES)[number];

export interface AuditEntry {
  readonly id: number;
  readonly occurredOnUtc: string;
  readonly action: string;
  readonly module: string;
  readonly outcome: AuditOutcome;
  readonly actor: string | null;
  readonly resourceId: string | null;
  readonly correlationId: string | null;
  readonly failureReason: string | null;
}

export interface AuditSummary {
  readonly succeeded: number;
  readonly failed: number;
  readonly denied: number;
}

export interface AuditFilter {
  readonly outcome: AuditOutcome | null;
  readonly actor: string | null;
  readonly from: string | null;
  readonly to: string | null;
  readonly page: number;
  readonly pageSize: number;
}

export const AuditPermissions = { read: 'audit.read' } as const;
