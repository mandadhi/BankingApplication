/** Mirrors the bank settings contract (docs/05-api/role-workflows-api.md, "Bank settings"). */
export type SettingType = 'Boolean' | 'Integer' | 'Decimal';

export interface Setting {
  readonly key: string;
  readonly label: string;
  readonly description: string;
  readonly type: SettingType;
  /** Always a string on the wire: "true", "10000", "0.5". */
  readonly value: string;
  readonly defaultValue: string;
  readonly min: number | null;
  readonly max: number | null;
  readonly unit: string | null;
  readonly updatedBy: string | null;
  readonly updatedAtUtc: string | null;
}

export interface SettingGroup {
  readonly category: string;
  readonly settings: readonly Setting[];
}

export const SettingsPermissions = {
  read: 'settings.read',
  manage: 'settings.manage',
} as const;
