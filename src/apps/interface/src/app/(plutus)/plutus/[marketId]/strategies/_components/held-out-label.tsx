/** Marks a figure as measured on an optimization's held-out period, not the period it was fitted to. */
export function HeldOutLabel() {
  return (
    <span
      className="ml-1.5 text-xs text-muted-foreground"
      title="Measured on the optimization’s held-out period, which the search never saw"
    >
      held-out
    </span>
  );
}
