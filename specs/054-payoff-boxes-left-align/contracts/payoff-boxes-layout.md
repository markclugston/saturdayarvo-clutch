# UI Contract: Payoff Boxes Layout

Left grouping and gap follow the box row in `src/clutch-web/src/features/dashboard/NetPositionCard.tsx`.

| Element | Classes |
|---|---|
| Row container | `grid gap-3 lg:w-fit lg:grid-cols-3` (replaces the `md` columns and `md:justify-between`) |
| Box | Unchanged, except the third box loses `md:flex-nowrap`; the then unused `className` prop is removed |

- From `lg`, the columns are equal and take the widest box's content; below it the boxes stack at full width (FR-002). `md` is too narrow for three equal columns.
- No width classes on a box.
- Boxes in one row keep equal heights (flex stretch, as now).
- All other classes, including box padding and the payment line's `md:whitespace-nowrap`, are unchanged (FR-004).
