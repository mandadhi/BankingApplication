/** One entry in the sidebar. Feature modules contribute entries; the shell never hard-codes them. */
export interface NavigationItem {
  readonly label: string;
  readonly path: string;
  /** Short glyph rendered by the shell. */
  readonly icon: string;
  /** Hidden unless the server reports this permission for the current user. */
  readonly permission?: string;
  /** Hidden from users with this permission: they reach the page from another one. */
  readonly hiddenWith?: string;
  /** Other paths of the same section, reached by tabs on its pages; they highlight this entry too. */
  readonly covers?: readonly string[];
  /** Sort order within the sidebar; lower first. */
  readonly order: number;
}

/** Items the user may see, in display order. */
export function visibleNavigation(
  items: readonly NavigationItem[],
  permissions: ReadonlySet<string>,
): NavigationItem[] {
  return items
    .filter(
      (item) =>
        (!item.permission || permissions.has(item.permission)) &&
        !(item.hiddenWith && permissions.has(item.hiddenWith)),
    )
    .sort((a, b) => a.order - b.order);
}

/** The entry to highlight: the most specific one that contains the page, so nested pages mark one entry only. */
export function activeNavigationPath(
  items: readonly NavigationItem[],
  pathname: string,
): string | null {
  let best: { path: string; matched: number } | null = null;
  for (const { path, covers = [] } of items) {
    for (const prefix of [path, ...covers]) {
      const contains = pathname === prefix || pathname.startsWith(`${prefix}/`);
      if (contains && prefix.length > (best?.matched ?? 0)) {
        best = { path, matched: prefix.length };
      }
    }
  }
  return best?.path ?? null;
}
