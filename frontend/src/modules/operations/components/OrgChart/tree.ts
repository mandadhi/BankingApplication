import type { Employee } from '../../types/operations';

export interface OrgNode {
  readonly id: string;
  readonly name: string;
  readonly jobTitle: string;
  readonly branchCode: string | null;
  readonly isActive: boolean;
  readonly reports: readonly OrgNode[];
}

/**
 * Builds the reporting tree. A manager outside the viewer's list still appears, as the top of their reports. Every
 * employee is shown exactly once, even when the data contains a reporting loop.
 */
export function buildOrgTree(employees: readonly Employee[]): OrgNode[] {
  const known = new Set(employees.map((e) => e.subjectId));
  const byManager = new Map<string, Employee[]>();
  const outside = new Map<string, OrgNode>();
  for (const e of employees) {
    const manager = e.managerSubjectId;
    if (!manager) {
      continue;
    }
    byManager.set(manager, [...(byManager.get(manager) ?? []), e]);
    if (!known.has(manager)) {
      outside.set(manager, {
        id: manager,
        name: e.managerName ?? manager,
        jobTitle: e.managerJobTitle ?? '',
        branchCode: null,
        isActive: true,
        reports: [],
      });
    }
  }

  const placed = new Set<string>();
  const reportsOf = (id: string): OrgNode[] =>
    (byManager.get(id) ?? [])
      .filter((e) => !placed.has(e.subjectId))
      .sort((a, b) => a.fullName.localeCompare(b.fullName))
      .flatMap((e) => (placed.has(e.subjectId) ? [] : [nodeOf(e)]));
  const nodeOf = (e: Employee): OrgNode => {
    placed.add(e.subjectId);
    return {
      id: e.subjectId,
      name: e.fullName,
      jobTitle: e.jobTitle,
      branchCode: e.branchCode,
      isActive: e.isActive,
      reports: reportsOf(e.subjectId),
    };
  };

  const roots: OrgNode[] = [...outside.values()].map((boss) => ({
    ...boss,
    reports: reportsOf(boss.id),
  }));
  roots.push(...employees.filter((e) => !e.managerSubjectId).map(nodeOf));
  // Only members of a loop are left; start it at the first of them.
  for (const e of employees) {
    if (!placed.has(e.subjectId)) {
      roots.push(nodeOf(e));
    }
  }
  return roots;
}
