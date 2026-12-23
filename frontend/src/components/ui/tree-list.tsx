import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
import type { TreeNode } from "@/lib/tree";

/** Rows under their parents (`toTree`), each level set in a little: branches and departments, folders, accounts. */
export function TreeList<T>({
  nodes,
  rowId,
  children,
  className,
  label,
}: {
  nodes: TreeNode<T>[];
  rowId: (row: T) => string;
  /** What a row shows; the rows above it are given nearest last. */
  children: (row: T, above: T[]) => ReactNode;
  className?: string;
  /** For screen readers: what the tree lists. */
  label: string;
}) {
  const level = (items: TreeNode<T>[], above: T[]) =>
    items.map(({ row, children: under }) => (
      <li key={rowId(row)}>
        {children(row, above)}
        {under.length > 0 && (
          <ul className="ml-2.5 border-line border-l pl-3 sm:pl-5">{level(under, [...above, row])}</ul>
        )}
      </li>
    ));
  return (
    <ul aria-label={label} className={cn("min-w-0", className)}>
      {level(nodes, [])}
    </ul>
  );
}
