/** Mirrors the Operations API contract (docs/05-api/role-workflows-api.md). */
export interface Branch {
  readonly code: string;
  readonly name: string;
  readonly city: string;
}

export type TaskType = 'AccountApproval' | 'TransferReview' | 'General';
export type TaskPriority = 'Low' | 'Normal' | 'High';
export type TaskStatus = 'Open' | 'Assigned' | 'InProgress' | 'Completed' | 'Cancelled';

export interface WorkTask {
  readonly taskId: string;
  readonly type: TaskType;
  readonly title: string;
  readonly description: string | null;
  readonly branchCode: string;
  readonly priority: TaskPriority;
  readonly status: TaskStatus;
  readonly relatedResourceId: string | null;
  readonly assigneeSubjectId: string | null;
  readonly assigneeName: string | null;
  readonly createdBy: string;
  readonly createdAtUtc: string;
  readonly assignedAtUtc: string | null;
  readonly startedAtUtc: string | null;
  readonly completedAtUtc: string | null;
  readonly completedBy: string | null;
  readonly completionNote: string | null;
  readonly dueAtUtc: string | null;
}

export interface MyWork {
  readonly current: WorkTask | null;
  readonly assigned: readonly WorkTask[];
  readonly available: readonly WorkTask[];
  readonly completedToday: number;
}

export interface TeamMember {
  readonly subjectId: string;
  readonly fullName: string;
  readonly jobTitle: string;
  readonly role: string;
  readonly branchCode: string;
  readonly currentTask: WorkTask | null;
  readonly assignedCount: number;
  readonly completedToday: number;
  readonly lastActivityAtUtc: string | null;
}

export interface TeamBoard {
  readonly members: readonly TeamMember[];
  readonly unassigned: readonly WorkTask[];
  readonly inProgressCount: number;
  readonly completedToday: number;
}

export interface CreateTaskRequest {
  readonly title: string;
  readonly description: string | null;
  readonly branchCode: string;
  readonly priority: TaskPriority;
  readonly assigneeSubjectId: string | null;
  readonly dueAtUtc: string | null;
}

export interface Employee {
  readonly subjectId: string;
  readonly fullName: string;
  readonly email: string;
  readonly role: string;
  readonly jobTitle: string;
  readonly branchCode: string;
  readonly managerSubjectId: string | null;
  /** Known even when the manager works outside the viewer's branches. */
  readonly managerName: string | null;
  readonly managerJobTitle: string | null;
  readonly isActive: boolean;
}

export interface BranchPerformance {
  readonly branchCode: string;
  readonly branchName: string;
  readonly month: string;
  readonly newAccounts: number;
  readonly newAccountsTarget: number;
  readonly transactions: number;
  readonly transactionsTarget: number;
  readonly employees: number;
  readonly openTasks: number;
}

export interface BranchTarget {
  readonly branchCode: string;
  readonly month: string;
  readonly newAccountsTarget: number;
  readonly transactionsTarget: number;
}

export interface InsightsOverview {
  readonly asOfUtc: string;
  readonly month: string;
  readonly customers: {
    readonly total: number;
    readonly newThisMonth: number;
    readonly verified: number;
  };
  readonly employees: { readonly total: number; readonly byRole: Readonly<Record<string, number>> };
  readonly accounts: {
    readonly total: number;
    readonly byStatus: Readonly<Record<string, number>>;
    readonly openedThisMonth: number;
    readonly pendingApproval: number;
  };
  readonly transfers: {
    readonly today: number;
    readonly thisMonth: number;
    readonly pendingReview: number;
    readonly failedOrReturned: number;
    readonly byType: Readonly<Record<string, number>>;
    readonly volumeThisMonth: readonly { readonly currency: string; readonly amount: number }[];
  };
  readonly tasks: {
    readonly open: number;
    readonly inProgress: number;
    readonly completedToday: number;
    readonly averageCompletionMinutes: number;
  };
  readonly branches: readonly BranchPerformance[];
}

export interface TaskListFilter {
  readonly status: TaskStatus | null;
  readonly page: number;
  readonly pageSize: number;
}

/** Permissions used by the module (see docs/05-api/role-workflows-api.md). */
export const OperationsPermissions = {
  branchesRead: 'branches.read',
  tasksWork: 'tasks.work',
  tasksManage: 'tasks.manage',
  employeesRead: 'employees.read',
  insightsRead: 'insights.read',
  insightsBranch: 'insights.branch',
  targetsManage: 'targets.manage',
} as const;
