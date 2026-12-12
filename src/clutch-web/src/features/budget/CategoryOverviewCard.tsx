import { ListBody, ListCard, ListCell, ListHead, ListHeaderCell, ListTable } from '@/components/ui/list'
import { cn } from '@/lib/utils'
import { sumAmounts, type OverviewRow } from './budgetTree'
import { money } from './format'

type CategoryOverviewCardProps = {
  rows: OverviewRow[]
  onSelect: (id: string) => void
}

/**
 * Every top-level category and Unallocated with the month's transactions and total (FR-004). It
 * follows the list standard (§12) except that a row is clickable as a whole, in place of an Edit
 * button column (approved difference, 071 plan).
 */
export function CategoryOverviewCard({ rows, onSelect }: CategoryOverviewCardProps) {
  return (
    <ListCard label="Category Overview">
      <ListTable caption="Category Overview">
        <ListHead>
          <tr>
            <ListHeaderCell>Category</ListHeaderCell>
            <ListHeaderCell numeric>Transactions</ListHeaderCell>
            <ListHeaderCell numeric>Total</ListHeaderCell>
          </tr>
        </ListHead>
        <ListBody>
          {rows.map((row) => <SelectableRow key={row.id} onSelect={onSelect} row={row} />)}
        </ListBody>
        <tfoot>
          <tr className="bg-raised font-semibold">
            <th className="px-3 py-2" scope="row">Total</th>
            <ListCell numeric>{rows.reduce((sum, row) => sum + row.count, 0)}</ListCell>
            <ListCell numeric>{money(sumAmounts(rows.map((row) => row.total)))}</ListCell>
          </tr>
        </tfoot>
      </ListTable>
    </ListCard>
  )
}

/** A row opened by a click anywhere on it; its button also receives Enter and Space (and is the row's name). */
export function SelectableRow({ row, onSelect }: { row: OverviewRow, onSelect: (id: string) => void }) {
  // The hover tint is on the cells, rounded at the row's ends like the navigation tabs (a row cannot round).
  const tint = 'group-hover:bg-hover'
  return (
    <tr className="hairline-b group cursor-pointer" onClick={() => onSelect(row.id)}>
      <ListCell className={cn('rounded-l-control', tint)}>
        <button
          aria-label={`Review ${row.name}`}
          // A 40px target that takes the cell's padding, so the row is no taller than the target.
          className="-my-2 flex min-h-10 min-w-10 items-center rounded-control text-left font-medium focus-visible:focus-ring"
          type="button"
        >
          {row.name}
        </button>
      </ListCell>
      <ListCell className={tint} numeric>{row.count}</ListCell>
      <ListCell className={cn('rounded-r-control', tint)} numeric>{money(row.total)}</ListCell>
    </tr>
  )
}
