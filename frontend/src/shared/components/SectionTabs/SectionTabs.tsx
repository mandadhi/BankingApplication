import { NavLink } from 'react-router';
import styles from './SectionTabs.module.css';

export interface SectionTab {
  readonly label: string;
  readonly to: string;
}

interface SectionTabsProps {
  /** What the pages have in common, for screen readers. */
  readonly label: string;
  readonly tabs: readonly SectionTab[];
}

/** Related pages next to each other, so that the sidebar needs one entry for all of them. */
export function SectionTabs({ label, tabs }: SectionTabsProps) {
  return (
    <nav className={styles.tabs} aria-label={label}>
      {tabs.map((tab) => (
        <NavLink key={tab.to} to={tab.to} end className={styles.tab}>
          {tab.label}
        </NavLink>
      ))}
    </nav>
  );
}
