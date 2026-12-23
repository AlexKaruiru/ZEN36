export interface TreeNode<T> {
  row: T;
  children: TreeNode<T>[];
}

/** Puts a flat list under its parents, in the order given. A row whose parent is not in the list becomes a top one. */
export function toTree<T>(
  rows: readonly T[],
  idOf: (row: T) => string,
  parentOf: (row: T) => string | null,
): TreeNode<T>[] {
  const nodes = new Map(rows.map((row) => [idOf(row), { row, children: [] as TreeNode<T>[] }]));
  const top: TreeNode<T>[] = [];
  for (const node of nodes.values()) {
    const parent = nodes.get(parentOf(node.row) ?? "");
    (parent?.children ?? top).push(node);
  }
  return top;
}
