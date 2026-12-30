import { humanize } from '@/shared/lib/humanize';

/** `ApproveAccountClosureCommand` → `Approve account closure`. */
export function actionLabel(action: string): string {
  return humanize(action.replace(/(Command|Query)$/, ''));
}
