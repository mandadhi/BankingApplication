import { apiClient } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import type {
  Branch,
  BranchPerformance,
  BranchTarget,
  CreateTaskRequest,
  Employee,
  InsightsOverview,
  MyWork,
  TaskListFilter,
  TeamBoard,
  WorkTask,
} from '../types/operations';

/** Typed client for branches, tasks, team, employees, insights and targets. */
export const operationsApi = {
  branches: (signal?: AbortSignal) => apiClient.get<Branch[]>('branches', { signal }),
  myWork: (signal?: AbortSignal) => apiClient.get<MyWork>('tasks/my', { signal }),
  claim: (taskId: string) => apiClient.post<WorkTask>(`tasks/${taskId}/claim`, { body: {} }),
  start: (taskId: string) => apiClient.post<WorkTask>(`tasks/${taskId}/start`, { body: {} }),
  release: (taskId: string) => apiClient.post<WorkTask>(`tasks/${taskId}/release`, { body: {} }),
  complete: (taskId: string, note: string | null) =>
    apiClient.post<WorkTask>(`tasks/${taskId}/complete`, { body: { note } }),
  listTasks: (filter: TaskListFilter, signal?: AbortSignal) =>
    apiClient.get<PagedResult<WorkTask>>('tasks', {
      params: { status: filter.status, page: filter.page, pageSize: filter.pageSize },
      signal,
    }),
  createTask: (request: CreateTaskRequest) => apiClient.post<WorkTask>('tasks', { body: request }),
  assign: (taskId: string, assigneeSubjectId: string) =>
    apiClient.post<WorkTask>(`tasks/${taskId}/assign`, { body: { assigneeSubjectId } }),
  team: (signal?: AbortSignal) => apiClient.get<TeamBoard>('team', { signal }),
  employees: (signal?: AbortSignal) => apiClient.get<Employee[]>('employees', { signal }),
  overview: (signal?: AbortSignal) =>
    apiClient.get<InsightsOverview>('insights/overview', { signal }),
  branchPerformance: (month: string, signal?: AbortSignal) =>
    apiClient.get<BranchPerformance[]>('insights/branches', { params: { month }, signal }),
  targets: (month: string, signal?: AbortSignal) =>
    apiClient.get<BranchTarget[]>('targets', { params: { month }, signal }),
  saveTarget: (target: BranchTarget) => apiClient.put<BranchTarget>('targets', { body: target }),
};

export const operationsKeys = {
  all: ['operations'] as const,
  branches: ['operations', 'branches'] as const,
  myWork: ['operations', 'tasks', 'my'] as const,
  tasks: ['operations', 'tasks'] as const,
  team: ['operations', 'team'] as const,
  employees: ['operations', 'employees'] as const,
  overview: ['operations', 'insights', 'overview'] as const,
  branchPerformance: (month: string) => ['operations', 'insights', 'branches', month] as const,
  targets: (month: string) => ['operations', 'targets', month] as const,
};
