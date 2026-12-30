import { apiClient } from '@/core/http';
import type { Setting, SettingGroup } from '../types/settings';

export const settingsApi = {
  list: (signal?: AbortSignal) => apiClient.get<SettingGroup[]>('settings', { signal }),
  update: (key: string, value: string) =>
    apiClient.put<Setting>(`settings/${encodeURIComponent(key)}`, { body: { value } }),
};

export const settingsKeys = {
  all: ['settings'] as const,
};
