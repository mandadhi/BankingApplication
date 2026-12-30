import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { LIVE_REFRESH_MS } from '@/core/query';
import { operationsApi, operationsKeys } from '../api/operationsApi';
import type { BranchTarget, CreateTaskRequest, WorkTask } from '../types/operations';

export function useBranches() {
  return useQuery({
    queryKey: operationsKeys.branches,
    queryFn: ({ signal }) => operationsApi.branches(signal),
    staleTime: 10 * 60_000,
  });
}

export function useMyWork() {
  return useQuery({
    queryKey: operationsKeys.myWork,
    queryFn: ({ signal }) => operationsApi.myWork(signal),
    refetchInterval: LIVE_REFRESH_MS,
  });
}

export function useTeam() {
  return useQuery({
    queryKey: operationsKeys.team,
    queryFn: ({ signal }) => operationsApi.team(signal),
    refetchInterval: LIVE_REFRESH_MS,
  });
}

export function useEmployees() {
  return useQuery({
    queryKey: operationsKeys.employees,
    queryFn: ({ signal }) => operationsApi.employees(signal),
  });
}

export function useInsights() {
  return useQuery({
    queryKey: operationsKeys.overview,
    queryFn: ({ signal }) => operationsApi.overview(signal),
    refetchInterval: LIVE_REFRESH_MS,
  });
}

export function useBranchPerformance(month: string) {
  return useQuery({
    queryKey: operationsKeys.branchPerformance(month),
    queryFn: ({ signal }) => operationsApi.branchPerformance(month, signal),
    refetchInterval: LIVE_REFRESH_MS,
  });
}

export function useTargets(month: string) {
  return useQuery({
    queryKey: operationsKeys.targets(month),
    queryFn: ({ signal }) => operationsApi.targets(month, signal),
  });
}

/** Task workflow actions; every change refreshes work queues and the team board. */
export function useTaskActions() {
  const queryClient = useQueryClient();
  const onSuccess = () => queryClient.invalidateQueries({ queryKey: operationsKeys.all });
  return {
    claim: useMutation({
      mutationFn: (task: WorkTask) => operationsApi.claim(task.taskId),
      onSuccess,
    }),
    start: useMutation({
      mutationFn: (task: WorkTask) => operationsApi.start(task.taskId),
      onSuccess,
    }),
    release: useMutation({
      mutationFn: (task: WorkTask) => operationsApi.release(task.taskId),
      onSuccess,
    }),
    complete: useMutation({
      mutationFn: ({ task, note }: { task: WorkTask; note: string | null }) =>
        operationsApi.complete(task.taskId, note),
      onSuccess,
    }),
    assign: useMutation({
      mutationFn: ({ task, assignee }: { task: WorkTask; assignee: string }) =>
        operationsApi.assign(task.taskId, assignee),
      onSuccess,
    }),
    create: useMutation({
      mutationFn: (request: CreateTaskRequest) => operationsApi.createTask(request),
      onSuccess,
    }),
  };
}

export function useSaveTarget() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (target: BranchTarget) => operationsApi.saveTarget(target),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: operationsKeys.all }),
  });
}
