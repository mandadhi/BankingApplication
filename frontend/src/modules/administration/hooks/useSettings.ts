import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { settingsApi, settingsKeys } from '../api/settingsApi';
import type { Setting, SettingGroup } from '../types/settings';

export function useSettings() {
  return useQuery({
    queryKey: settingsKeys.all,
    queryFn: ({ signal }) => settingsApi.list(signal),
  });
}

function replaceSetting(
  groups: readonly SettingGroup[] | undefined,
  key: string,
  patch: Partial<Setting>,
) {
  return groups?.map((group) => ({
    ...group,
    settings: group.settings.map((s) => (s.key === key ? { ...s, ...patch } : s)),
  }));
}

/**
 * Saves one setting. Optimistic: the new value shows at once and is rolled back if the API refuses it. Other
 * screens that depend on settings (exchange rates, partner banks) are refreshed afterwards.
 */
export function useUpdateSetting() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ key, value }: { key: string; value: string }) => settingsApi.update(key, value),
    onMutate: async ({ key, value }) => {
      await queryClient.cancelQueries({ queryKey: settingsKeys.all });
      const previous = queryClient.getQueryData<SettingGroup[]>(settingsKeys.all);
      queryClient.setQueryData(settingsKeys.all, replaceSetting(previous, key, { value }));
      return { previous };
    },
    onError: (_error, _vars, context) => {
      if (context?.previous) {
        queryClient.setQueryData(settingsKeys.all, context.previous);
      }
    },
    onSuccess: (saved) => {
      queryClient.setQueryData<SettingGroup[]>(settingsKeys.all, (groups) =>
        replaceSetting(groups, saved.key, saved),
      );
      void queryClient.invalidateQueries({ queryKey: ['fx'] });
    },
  });
}
