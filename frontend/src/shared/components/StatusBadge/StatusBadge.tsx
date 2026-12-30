import { cx } from '../../lib/classNames';
import { humanize } from '../../lib/humanize';
import styles from './StatusBadge.module.css';

export type BadgeTone = 'neutral' | 'success' | 'warning' | 'danger' | 'info';

interface StatusBadgeProps {
  readonly label: string;
  readonly tone?: BadgeTone;
}

/**
 * Generic status pill. Business-agnostic: the caller maps its own statuses to tones.
 * Colour is never the only signal; the text label is always rendered.
 */
export function StatusBadge({ label, tone = 'neutral' }: StatusBadgeProps) {
  return (
    <span className={cx(styles.badge, styles[tone])} data-tone={tone}>
      {humanize(label)}
    </span>
  );
}
