import type { CurrentUser } from './session';

const ROLE_NAMES: Readonly<Record<string, string>> = {
  BankAdmin: 'Bank admin',
  BranchManager: 'Branch manager',
  Teller: 'Teller',
  Auditor: 'Auditor',
  Customer: 'Customer',
};

/** Friendly role description for the header, e.g. `Teller · BR001` or `Customer`. */
export function roleLabel(user: Pick<CurrentUser, 'roles' | 'scope'>): string {
  const roles = user.roles.map((role) => ROLE_NAMES[role] ?? role).join(', ') || 'No role';
  return user.scope.branchCodes.length > 0
    ? `${roles} · ${user.scope.branchCodes.join(', ')}`
    : roles;
}

/** Friendly name of one platform role, e.g. `BranchManager` → `Branch manager`. */
export function roleName(role: string): string {
  return ROLE_NAMES[role] ?? role;
}
